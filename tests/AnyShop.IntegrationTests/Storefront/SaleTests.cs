using System.Net;
using System.Text.Json;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Catalog.Application.Products;
using AnyShop.Modules.Catalog.Application.ProductTypes;
using AnyShop.Modules.Catalog.Application.Shop.GetShopProduct;
using AnyShop.Modules.Catalog.Application.Shop.GetShopProducts;
using AnyShop.Modules.Orders.Application.Offline.GetPriceList;
using AnyShop.Modules.Orders.Application.Online.QuoteCart;

namespace AnyShop.IntegrationTests.Storefront;

/// <summary>An event can make things cheaper, and only while it lasts (rule 2.7).</summary>
public sealed class SaleTests : IAsyncLifetime
{
    private Shop _shop = null!;
    private HttpClient _visitor = null!;
    private DateTimeOffset _now;
    private string _kind = null!;

    public async ValueTask InitializeAsync()
    {
        _shop = await Shop.StartAsync();
        await _shop.OpenWebShopAsync(withBankAccount: false);
        _visitor = _shop.Factory.CreateBrowser();
        var now = _shop.Factory.Clock.GetUtcNow();
        _now = new DateTimeOffset(now.Year, now.Month, now.Day, now.Hour, now.Minute, 0, TimeSpan.Zero);
        var book = await ProductAsync(await _shop.AddBookAsync());
        _kind = (await _shop.GetAsync<List<ProductTypeResponse>>("/api/product-types")).Single(t => t.Id == book.ProductTypeId).Key;
    }

    public ValueTask DisposeAsync() => _shop.DisposeAsync();

    [Fact]
    public async Task Everybody_pays_the_lower_price_until_the_event_ends_and_not_a_second_longer()
    {
        var book = await _shop.AddBookAsync(price: 99_999, stock: 9);
        await PublishAsync(new { @for = "kind", kind = _kind, percent = 25 });
        // 74,999.25 is rounded like every amount (rule 1.2).
        Assert.Equal(74_999m, (await QuoteAsync(book)).Total);
        await _shop.PlaceOkAsync(74_999, [(book, 1)]);
        var order = await _shop.SellOkAsync(book, 2, 149_998);
        Assert.Equal(74_999m, order.Lines[0].UnitPrice);
        Assert.Equal((99_999m, 74_999m), ((await VariantAsync(book)).Price, (await VariantAsync(book)).SalePrice));

        _shop.Factory.Clock.Skip(_now.AddDays(1).AddSeconds(1) - _shop.Factory.Clock.GetUtcNow());
        await _shop.Owner.SignInAsync(ShopFactory.OwnerEmail, ShopFactory.OwnerPassword);
        await _shop.Owner.ConfirmAsync();
        Assert.Equal(99_999m, (await QuoteAsync(book)).Total);
        Assert.Equal(HttpStatusCode.Conflict, (await _shop.SellAsync(Guid.NewGuid(), 74_999, (book, 1))).Status);
        await _shop.SellOkAsync(book, 1, 99_999);
        Assert.Null((await VariantAsync(book)).SalePrice);
        // What was sold during the event is worth what the customer paid.
        Assert.Equal(74_999m, (await _shop.ReturnPartAsync(order, 1)).Status == HttpStatusCode.Created ? (await _shop.GetOrderAsync(order.Id)).Returns[0].Amount : 0);
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task The_closest_offer_counts_and_the_list_of_the_web_shop_knows_it()
    {
        var (dear, cheap, normal) = (await _shop.AddBookAsync(price: 200_000, stock: 1), await _shop.AddBookAsync(price: 100_000, stock: 1), await _shop.AddBookAsync(price: 90_000, stock: 1));
        await PublishAsync(new { @for = "everything", percent = 5 }, new { @for = "kind", kind = "something-else", percent = 90 }, new { @for = "product", product = (await ProductAsync(dear)).Id, percent = 60 },
            new { @for = "product", product = (await ProductAsync(dear)).Id, percent = 50 });
        Assert.Equal([80_000m, 95_000m, 85_500m], [(await QuoteAsync(dear)).Total, (await QuoteAsync(cheap)).Total, (await QuoteAsync(normal)).Total]);

        var list = await ListAsync("sort=Cheapest&inStock=true");
        Assert.Equal([(80_000m, 200_000m), (85_500m, 90_000m), (95_000m, 100_000m)], list.Products.Select(p => (p.Price, p.RegularPrice!.Value)));
        Assert.Equal([95_000m], (await ListAsync("sort=Dearest&inStock=true&size=1")).Products.Select(p => p.Price));
        Assert.Equal([80_000m], (await ListAsync("sort=Dearest&inStock=true&size=1&page=3")).Products.Select(p => p.Price));
        var page = (await _visitor.SendAsync(HttpMethod.Get, $"/api/web-shop/products/{list.Products[0].Slug}")).Read<ShopProductResponse>();
        Assert.Equal((80_000m, 200_000m), (page.Variants[0].Price, page.Variants[0].RegularPrice));
    }

    [Fact]
    public async Task A_sale_can_be_only_for_the_web_shop_and_for_a_few_products()
    {
        var (chosen, other) = (await _shop.AddBookAsync(stock: 3), await _shop.AddBookAsync(stock: 3));
        Assert.Empty((await ListAsync("onSale=true")).Products);
        await PublishAsync("online", new { @for = "product", product = (await ProductAsync(chosen)).Id, percent = 10 });
        Assert.Equal(72_000m, (await QuoteAsync(chosen)).Total);
        Assert.Equal(80_000m, (await QuoteAsync(other)).Total);
        await _shop.SellOkAsync(chosen, 1, 80_000);
        Assert.Null((await VariantAsync(chosen)).SalePrice);
        Assert.Equal(72_000m, Assert.Single((await ListAsync("onSale=true")).Products).Price);
    }

    [Fact]
    public async Task A_piece_with_its_own_price_keeps_it_and_a_till_without_a_connection_knows_the_sale()
    {
        var phone = await _shop.AddPhoneAsync(5_000_000, "S1", "S2");
        var unit = (await _shop.GetAsync<List<AnyShop.Modules.Inventory.Application.Units.UnitResponse>>($"/api/stock-units?variantId={phone}")).Single(u => u.Serial == "S1").Id;
        await _shop.Owner.SendAsync(HttpMethod.Put, $"/api/stock-units/{unit}/price", new { price = 4_000_000 });
        await PublishAsync(new { @for = "everything", percent = 10 });
        Assert.Equal(HttpStatusCode.Created, (await _shop.SellSerialAsync(phone, "S1", 4_000_000)).Status);
        Assert.Equal(HttpStatusCode.Created, (await _shop.SellSerialAsync(phone, "S2", 4_500_000)).Status);

        var till = Guid.NewGuid();
        await _shop.PostAsync("/api/offline-tills", new { id = till, locationId = _shop.LocationId, name = "Front" });
        await _shop.Owner.ConfirmAsync();
        await _shop.PostAsync($"/api/offline-tills/{till}/allow", new { });
        var list = (await _shop.GetAsync<TillState>($"/api/offline-tills/{till}/price-list")).PriceList!;
        Assert.Equal(4_500_000m, list.Items.Single(i => i.Id == phone).Price);
    }

    [Fact]
    public async Task The_person_who_approves_reads_names_and_nothing_unknown_gets_cheaper()
    {
        var book = await ProductAsync(await _shop.AddBookAsync());
        var draft = await _shop.Owner.CreateDraftAsync(new Change("events", "sale", Event("online", new { @for = "product", product = book.Id, percent = 20 }, new { @for = "kind", kind = _kind, percent = 10 }, new { @for = "everything", percent = 5 })));
        Assert.Empty(draft.Problems);
        var line = draft.Preview.SelectMany(d => d.Lines).Single(l => l.Label == "Lower prices").After!;
        Assert.Contains($"20% less for {book.Name} ({book.Variants[0].Sku})", line);
        Assert.Contains($"10% less for all products of the type \"Book\"; 5% less for everything", line);

        foreach (var (offer, message) in new (object, string)[] { (new { @for = "product", product = Guid.NewGuid(), percent = 5 }, "does not exist"), (new { @for = "everything", percent = 100 }, "from 1 to 90"), (new { @for = "everything", percent = -5 }, "from 1 to 90") })
        {
            Assert.Contains((await _shop.Owner.CreateDraftAsync(new Change("events", "sale", Event("everywhere", offer)))).Problems, p => p.Message.Contains(message));
        }
    }

    /// <summary>What a single customer bought is nobody's business, so it takes three orders.</summary>
    [Fact]
    public async Task What_customers_buy_together_is_suggested_once_enough_of_them_did()
    {
        var (lamp, bulb, other) = (await _shop.AddBookAsync(stock: 9), await _shop.AddBookAsync(stock: 9), await _shop.AddBookAsync(stock: 9));
        Task<Reply> TogetherAsync() => _visitor.SendAsync(HttpMethod.Get, $"/api/web-shop/goes-with?variant={lamp}");
        for (var i = 0; i < 2; i++)
        {
            await _shop.SellAsync(Guid.NewGuid(), 160_000, (lamp, 1), (bulb, 1));
        }

        await _shop.SellAsync(Guid.NewGuid(), 160_000, (lamp, 1), (other, 1));
        // Nobody can push a product with orders that they never pay.
        await _shop.PlaceOkAsync(160_000, [(lamp, 1), (bulb, 1)]);
        Assert.Empty((await TogetherAsync()).Read<List<Guid>>());
        await _shop.SellAsync(Guid.NewGuid(), 160_000, (lamp, 1), (bulb, 1));
        Assert.Equal([bulb], (await TogetherAsync()).Read<List<Guid>>());
        Assert.Equal((await ProductAsync(bulb)).Name, Assert.Single((await ListAsync($"variant={bulb}")).Products).Name);
        Assert.Empty((await _visitor.SendAsync(HttpMethod.Get, "/api/web-shop/goes-with")).Read<List<Guid>>());

        // The most common one comes first, also in the list of the products.
        for (var i = 0; i < 4; i++)
        {
            await _shop.SellAsync(Guid.NewGuid(), 160_000, (lamp, 1), (other, 1));
        }

        Assert.Equal([other, bulb], (await TogetherAsync()).Read<List<Guid>>());
        Assert.Equal([(await ProductAsync(bulb)).Name, (await ProductAsync(other)).Name], (await ListAsync($"variant={bulb}&variant={other}")).Products.Select(p => p.Name));

        // What only the counter sells stays unknown, and the cart does not tell its name either.
        var hidden = await ProductAsync(other);
        var body = new { name = hidden.Name, isOnline = false, imageIds = Array.Empty<Guid>(), description = "" };
        var changed = await _shop.Owner.SendAsync(HttpMethod.Put, $"/api/products/{hidden.Id}", body);
        Assert.True(changed.Status == HttpStatusCode.OK, changed.Body);
        Assert.Equal([bulb], (await TogetherAsync()).Read<List<Guid>>());
        Assert.DoesNotContain(hidden.Name, JsonSerializer.Serialize(await QuoteAsync(other)));
    }

    [Fact]
    public async Task Forgetting_what_gets_cheaper_never_makes_everything_cheaper()
    {
        foreach (var offer in new object[] { new { percent = 10 }, new { @for = "kind", percent = 10 }, new { @for = "product", percent = 10 }, new { @for = "product", product = "", kind = _kind, percent = 10 } })
        {
            Assert.Contains((await _shop.Owner.CreateDraftAsync(new Change("events", "sale", Event("everywhere", offer)))).Problems, p => p.Message.Contains("does not say which"));
        }

        var cheap = await _shop.AddBookAsync(price: 4, stock: 1);
        await PublishAsync(new { @for = "everything", percent = 90 });
        Assert.Equal(1m, (await QuoteAsync(cheap)).Total);
    }

    private object Event(string where, params object[] prices) => new
    {
        name = "Sale", from = _now.AddHours(-1).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'"), to = _now.AddDays(1).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'"), where, prices,
    };

    private Task PublishAsync(params object[] prices) => PublishAsync("everywhere", prices);

    private Task PublishAsync(string where, params object[] prices) => _shop.Owner.PublishAsync(new Change("events", "sale", Event(where, prices)));

    private async Task<ProductResponse> ProductAsync(Guid variantId) =>
        (await _shop.GetAsync<List<ProductResponse>>("/api/products")).Single(p => p.Variants.Any(v => v.Id == variantId));

    private async Task<VariantResponse> VariantAsync(Guid id) => (await ProductAsync(id)).Variants.Single(v => v.Id == id);

    private async Task<ShopProductsResponse> ListAsync(string query) => (await _visitor.SendAsync(HttpMethod.Get, $"/api/web-shop/products?{query}")).Read<ShopProductsResponse>();

    private async Task<CartResponse> QuoteAsync(Guid variantId) => (await _visitor.SendAsync(HttpMethod.Post, "/api/web-shop/cart",
        new { lines = new[] { new { variantId, quantity = 1 } }, delivery = "Pickup" })).Read<CartResponse>();
}
