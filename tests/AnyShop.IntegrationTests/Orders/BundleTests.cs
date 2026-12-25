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
