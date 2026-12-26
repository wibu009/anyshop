using System.Net;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Catalog.Application.Products;
using AnyShop.Modules.Orders.Application.Orders.GetOrder;

namespace AnyShop.IntegrationTests.Orders;

/// <summary>Several goods for one price (rule 2.17).</summary>
public sealed class BundleTests : IAsyncLifetime
{
    private const decimal Price = 100_000;
    private Shop _shop = null!;
    private Guid _book;
    private Guid _pen;
    private Guid _box;

    public async ValueTask InitializeAsync()
    {
        _shop = await Shop.StartAsync();
        (_book, _pen) = (await _shop.AddBookAsync(stock: 5), await _shop.AddBookAsync(price: 10_000, stock: 5, unitCost: 4_000));
        var type = await _shop.AddTypeAsync("gift", new { name = "Gift box", trackingMode = "Bundle", attributes = Array.Empty<object>() });
        var made = await _shop.PostAsync("/api/products", new { productTypeId = type.Id, name = "Box", sku = "BOX", price = Price });
        Assert.True(made.Status == HttpStatusCode.Created, made.Body);
        _box = made.Read<ProductResponse>().Variants.Single().Id;
    }

    public ValueTask DisposeAsync() => _shop.DisposeAsync();

    [Fact]
    public async Task A_box_takes_its_parts_out_and_brings_them_back()
    {
        Assert.Equal("bundle_empty", (await _shop.SellAsync(Guid.NewGuid(), Price, (_box, 1))).ErrorCode);
        await FillAsync((_book, 1), (_pen, 2));
        var order = await _shop.SellOkAsync(_box, 2, 2 * Price);
        // 50,000 + 2 × 4,000.
        Assert.Equal((58_000m, "Dune"), (order.Lines[0].UnitCost, order.Lines[0].Parts[0].Name));
        Assert.Equal((3m, 1m), await StockAsync());
        // One pen is left, and a box needs two.
        Assert.Equal("insufficient_stock", (await _shop.SellAsync(Guid.NewGuid(), Price, (_box, 1))).ErrorCode);

        // The box has something else in it now. What was sold brings back what was in it then.
        await FillAsync((_book, 1));
        Assert.Equal(HttpStatusCode.Created, (await _shop.ReturnPartAsync(order, 1)).Status);
        Assert.Equal((4m, 3m), await StockAsync());
        Assert.Equal(HttpStatusCode.Created, (await _shop.ReturnPartAsync(order, 1, condition: "Damaged")).Status);
        Assert.Equal((4m, 3m), await StockAsync());
        Assert.Equal(0, await _shop.CountAsync("stock_movements", $"variant_id = '{_box}'"));
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task The_web_shop_sells_as_many_boxes_as_there_are_parts()
    {
        await _shop.OpenWebShopAsync();
        await FillAsync((_book, 1), (_pen, 2));
        var product = (await _shop.GetAsync<List<ProductResponse>>("/api/products")).Single(p => p.Name == "Box");
        var shown = await _shop.GetAsync<System.Text.Json.JsonElement>($"/api/web-shop/products/{product.Slug}");
        var variant = shown.GetProperty("variants")[0];
        Assert.Equal(("2", 2, "Dune"), (variant.GetProperty("available").GetString(), variant.GetProperty("parts").GetArrayLength(), variant.GetProperty("parts")[0].GetProperty("name").GetString()));

        // The order holds the parts, so the counter cannot sell them any more.
        var order = await _shop.PlaceOkAsync(2 * Price, [(_box, 2)], "Pickup");
        Assert.Equal("insufficient_stock", (await _shop.SellAsync(Guid.NewGuid(), 20_000, (_pen, 2))).ErrorCode);
        Assert.Contains("sold out", (await _shop.PostAsync("/api/web-shop/cart", new { lines = new[] { new { variantId = _box, quantity = 1 } }, delivery = "Pickup" })).Body);
        // Also while the order is open: a copy of the data is checked before it is used.
        await _shop.CheckBooksAsync();
        await FillAsync((_book, 3));
        Assert.Equal(HttpStatusCode.OK, (await _shop.PostAsync($"/api/online-orders/{order.Id}/hand-over", new { expectedAmount = 2 * Price })).Status);
        Assert.Equal((3m, 1m), await StockAsync());
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task The_last_part_goes_into_one_box_only()
    {
        await FillAsync((_book, 3));
        var replies = await _shop.Database.OverlapAsync($"SELECT 1 FROM variants WHERE id = '{_book}' FOR UPDATE",
            () => _shop.SellAsync(Guid.NewGuid(), Price, (_box, 1)), () => _shop.SellAsync(Guid.NewGuid(), 3 * 80_000, (_book, 3)));
        Assert.Equal([HttpStatusCode.Created, HttpStatusCode.Conflict], replies.Select(r => r.Status).Order());
        Assert.Equal(2, await _shop.OnHandAsync(_book));
        await _shop.CheckBooksAsync();
    }

    /// <summary>The cart looks at everything together, and a pen that comes later is not for the box.</summary>
    [Fact]
    public async Task A_box_and_its_part_share_what_is_there()
    {
        await _shop.OpenWebShopAsync();
        await FillAsync((_book, 1), (_pen, 2));
        await _shop.SellOkAsync(_pen, 3, 30_000);
        object cart = new { lines = new[] { new { variantId = _box, quantity = 1 }, new { variantId = _pen, quantity = 1 } }, delivery = "Pickup" };
        Assert.Contains("sold out", (await _shop.PostAsync("/api/web-shop/cart", cart)).Body);
        var both = WebShopClient.NewOrder(Price + 10_000, [(_pen, 1), (_box, 1)], "Pickup", "BankTransfer");
        Assert.Equal("insufficient_stock", (await _shop.PlaceAsync(both)).ErrorCode);

        // Now the single one may come later. The box still gets the two that are there.
        var product = (await _shop.GetAsync<List<ProductResponse>>("/api/products")).Single(p => p.Variants.Any(v => v.Id == _pen));
        var day = DateOnly.FromDateTime(_shop.Factory.Clock.GetUtcNow().UtcDateTime).AddDays(9);
        Assert.Equal(HttpStatusCode.OK, (await _shop.Owner.SendAsync(HttpMethod.Put, $"/api/products/{product.Id}", new { product.Name, isOnline = true, preorderMost = 1, expectedOn = day })).Status);
        var quote = (await _shop.PostAsync("/api/web-shop/cart", cart)).Read<Modules.Orders.Application.Online.QuoteCart.CartResponse>();
        Assert.Empty(quote.Problems);
        Assert.Equal((null, day), (quote.Lines[0].ExpectedOn, quote.Lines[1].ExpectedOn));
        Assert.Equal("goods_not_there", (await _shop.PlaceAsync(both)).ErrorCode);
        var body = System.Text.Json.JsonSerializer.SerializeToNode(both.Body, System.Text.Json.JsonSerializerOptions.Web)!.AsObject();
        body["waitsFor"] = day.ToString("yyyy-MM-dd");
        var placed = await _shop.PlaceAsync(both with { Body = body });
        Assert.True(placed.Status == HttpStatusCode.Created, placed.Body);
        await _shop.CheckBooksAsync();
        var early = WebShopClient.NewOrder(Price, [(_box, 1)], "Pickup", "BankTransfer");
        Assert.Equal("insufficient_stock", (await _shop.PlaceAsync(early)).ErrorCode);
    }

    /// <summary>Guests pay for what they got, whatever is in the box by now, and nobody brings them something that has expired.</summary>
    [Fact]
    public async Task A_table_pays_for_the_box_that_it_got()
    {
        await _shop.SetAsync("uses-tabs", true);
        await _shop.AddTypeAsync("food", new { name = "Food", trackingMode = "Batch", attributes = Array.Empty<object>() });
        var cake = (await _shop.PostAsync("/api/products", new { productTypeId = (await _shop.GetAsync<List<Modules.Catalog.Application.ProductTypes.ProductTypeResponse>>("/api/product-types")).Single(t => t.Key == "food").Id, name = "Cake", sku = "CAKE", price = 5_000 })).Read<ProductResponse>().Variants.Single().Id;
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(_shop.Factory.Clock.GetUtcNow(), "Asia/Ho_Chi_Minh").DateTime);
        var came = await _shop.PostAsync("/api/goods-receipts", new { id = Guid.NewGuid(), locationId = _shop.LocationId, lines = new object[] { new { variantId = cake, quantity = 2, unitCost = 1_000, batch = "A", expiresOn = today }, new { variantId = cake, quantity = 1, unitCost = 1_000, batch = "B", expiresOn = today.AddDays(9) } } });
        Assert.True(came.Status < HttpStatusCode.BadRequest, came.Body);
        _shop.Factory.Clock.Skip(TimeSpan.FromDays(1));
        await _shop.Owner.SignInAsync(ShopFactory.OwnerEmail, ShopFactory.OwnerPassword);
        await FillAsync((_book, 1), (cake, 1));
        var table = Guid.NewGuid();
        Task<Reply> OrderAsync(decimal quantity) => _shop.PostAsync("/api/tabs/rounds", new { id = Guid.NewGuid(), tabId = table, locationId = _shop.LocationId, name = "1", lines = new[] { new { variantId = _box, quantity } } });
        Assert.Equal("insufficient_stock", (await OrderAsync(2)).ErrorCode);
        Assert.Equal(HttpStatusCode.NoContent, (await OrderAsync(1)).Status);

        await FillAsync((_pen, 5));
        var line = (await _shop.GetAsync<List<Modules.Orders.Application.Tabs.TabResponse>>($"/api/tabs?locationId={_shop.LocationId}")).Single().Lines[0].Id;
        var paid = await _shop.PostAsync("/api/counter-sales", new { id = Guid.NewGuid(), tabId = table, locationId = _shop.LocationId, expectedTotal = Price, lines = new[] { new { variantId = _box, quantity = 1, tabLineId = line } } });
        Assert.True(paid.Status == HttpStatusCode.Created, paid.Body);
        Assert.Equal((4m, 5m, 2m), (await _shop.OnHandAsync(_book), await _shop.OnHandAsync(_pen), await _shop.OnHandAsync(cake)));
        Assert.Equal(51_000, paid.Read<OrderResponse>().Lines[0].UnitCost);
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task Not_everything_can_be_a_part()
    {
        var (phone, coffee) = (await _shop.AddPhoneAsync(5_000_000, "A"), await _shop.AddCoffeeAsync());
        foreach (var part in new[] { phone, coffee, _box })
        {
            Assert.True((await PutAsync((part, 1))).Status >= HttpStatusCode.BadRequest);
        }

        Assert.Equal(HttpStatusCode.BadRequest, (await PutAsync((_book, 0.5m))).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await _shop.ReceiveAsync(_box, 1, 1)).Status);
        var draft = await _shop.Owner.CreateDraftAsync(new Change("productTypes", "gift", new
        {
            name = "Gift box", trackingMode = "Bundle", attributes = Array.Empty<object>(), extras = new[] { new { key = "a", name = "A", items = new[] { new { key = "b", name = "B", price = 1 } } } },
        }));
        Assert.Contains("no extras", Assert.Single(draft.Problems).Message);
    }

    private Task<Reply> PutAsync(params (Guid Part, decimal Amount)[] parts) =>
        _shop.Owner.SendAsync(HttpMethod.Put, "/api/recipes", new { variantId = _box, items = parts.Select(p => new { ingredientId = p.Part, amount = p.Amount }) });

    private async Task FillAsync(params (Guid Part, decimal Amount)[] parts)
    {
        var reply = await PutAsync(parts);
        Assert.True(reply.Status < HttpStatusCode.BadRequest, reply.Body);
    }

    private async Task<(decimal Books, decimal Pens)> StockAsync() => (await _shop.OnHandAsync(_book), await _shop.OnHandAsync(_pen));
}
