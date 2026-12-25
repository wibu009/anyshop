using System.Net;
using System.Text.Json;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Catalog.Application.Products;
using AnyShop.Modules.Orders.Application.CounterSales.ScanCode;
using AnyShop.Modules.Orders.Application.Online.QuoteCart;
using AnyShop.Modules.Orders.Application.Orders.GetOrder;

namespace AnyShop.IntegrationTests.Orders;

/// <summary>Goods that are sold by the kilogram, the meter or the liter (rule 2.4).</summary>
public sealed class WeightTests : IAsyncLifetime
{
    private Shop _shop = null!;
    private Guid _apples;

    public async ValueTask InitializeAsync()
    {
        _shop = await Shop.StartAsync();
        var type = await _shop.AddTypeAsync("fruit", new { name = "Fruit", unit = "Kilogram", taxRate = 8, attributes = Array.Empty<object>() });
        var made = await _shop.PostAsync("/api/products", new { productTypeId = type.Id, name = "Apples", sku = "00042", price = 45_000 });
        Assert.True(made.Status == HttpStatusCode.Created, made.Body);
        _apples = made.Read<ProductResponse>().Variants.Single().Id;
    }

    public ValueTask DisposeAsync() => _shop.DisposeAsync();

    [Fact]
    public async Task Stock_money_and_books_agree_to_the_gram()
    {
        Assert.Equal(HttpStatusCode.Created, (await _shop.ReceiveAsync(_apples, 12.5m, 30_000)).Status);
        // 0.355 × 45,000 = 15,975.
        var sold = await _shop.SellAsync(Guid.NewGuid(), 15_975, (_apples, 0.355m));
        Assert.True(sold.Status == HttpStatusCode.Created, sold.Body);
        var order = sold.Read<OrderResponse>();
        Assert.Equal((0.355m, "Kilogram"), (order.Lines[0].Quantity, order.Lines[0].Unit.ToString()));
        Assert.Equal(12.145m, await StockAsync());

        // Three parts that do not divide evenly, and together exactly the price.
        foreach (var part in new[] { 0.1m, 0.1m, 0.155m })
        {
            Assert.Equal(HttpStatusCode.Created, (await _shop.ReturnPartAsync(order, part)).Status);
        }

        Assert.Equal(15_975, (await _shop.GetOrderAsync(order.Id)).Refunds.Sum(r => r.Amount));
        Assert.Equal(12.5m, await StockAsync());
        Assert.NotEqual(HttpStatusCode.Created, (await _shop.ReturnPartAsync(order, 0.001m)).Status);
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task Nobody_divides_a_gram_or_a_book()
    {
        var book = await _shop.AddBookAsync(stock: 5);
        await _shop.ReceiveAsync(_apples, 5, 1);
        foreach (var (variant, quantity) in new[] { (_apples, 0.3555m), (_apples, 0m), (_apples, -0.5m), (book, 0.5m) })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await _shop.SellAsync(Guid.NewGuid(), 1, (variant, quantity))).Status);
            Assert.Equal(HttpStatusCode.BadRequest, (await _shop.ReceiveAsync(variant, quantity, 1)).Status);
        }

        var body = new { id = Guid.NewGuid(), locationId = _shop.LocationId, reason = "Damaged", lines = new[] { new { variantId = book, quantity = 0.5 } } };
        Assert.Equal(HttpStatusCode.BadRequest, (await _shop.PostAsync("/api/stock-write-offs", body)).Status);
        var order = (await _shop.SellAsync(Guid.NewGuid(), 160_000, (book, 2))).Read<OrderResponse>();
        Assert.Equal(HttpStatusCode.BadRequest, (await _shop.ReturnPartAsync(order, 0.5m)).Status);
        await _shop.CheckBooksAsync();
    }

    /// <summary>2 1 | 0 0 0 4 2 | 0 1 2 5 0 | check digit.</summary>
    [Fact]
    public async Task The_label_of_a_scale_says_what_it_is_and_how_much()
    {
        const string Label = "2100042012509";
        Assert.Equal(HttpStatusCode.NotFound, (await ScanAsync(Label)).Status);
        await _shop.SetAsync("scale-labels", "21");
        var scan = (await ScanAsync(Label)).Read<ScanResponse>();
        Assert.Equal((_apples, 1.25m), (scan.VariantId, scan.Quantity));
        // A wrong check digit, no weight, and the label of another shop.
        foreach (var wrong in new[] { "2100042012500", "2100042000001", "2200042012506" })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await ScanAsync(wrong)).Status);
        }

        // Five digits that belong to a book.
        var book = await _shop.AddBookAsync();
        await _shop.Database.ExecuteAsync($"UPDATE variants SET sku = '00043' WHERE id = '{book}'");
        Assert.Equal("not_by_weight", (await ScanAsync("2100043012508")).ErrorCode);
        Assert.Null((await ScanAsync("00042")).Read<ScanResponse>().Quantity);
    }

    [Fact]
    public async Task Customers_of_the_web_shop_buy_a_part_of_a_kilogram()
    {
        await _shop.OpenWebShopAsync();
        await _shop.ReceiveAsync(_apples, 2, 30_000);
        var product = (await _shop.GetAsync<List<ProductResponse>>("/api/products")).Single(p => p.Name == "Apples");
        Assert.Equal(HttpStatusCode.OK, (await _shop.Owner.SendAsync(HttpMethod.Put, $"/api/products/{product.Id}", new { name = "Apples", isOnline = true })).Status);
        var shown = await _shop.GetAsync<JsonElement>($"/api/web-shop/products/{product.Slug}");
        Assert.Equal(("Kilogram", "2"), (shown.GetProperty("unit").GetString(), shown.GetProperty("variants")[0].GetProperty("available").GetString()![..1]));
        var cart = await _shop.PostAsync("/api/web-shop/cart", new { lines = new[] { new { variantId = _apples, quantity = 0.25 } }, delivery = "Pickup" });
        Assert.True(cart.Status == HttpStatusCode.OK, cart.Body);
        Assert.Equal((11_250, "Kilogram"), cart.Read<CartResponse>().Lines.Single() is var line ? (line.LineTotal, line.Unit.ToString()) : default);
    }

    /// <summary>Ten pieces must not become ten kilograms.</summary>
    [Fact]
    public async Task What_it_is_sold_by_cannot_change_once_there_was_stock()
    {
        var change = new Change("productTypes", "fruit", new { name = "Fruit", unit = "Meter", attributes = Array.Empty<object>() });
        await _shop.Owner.PublishAsync(change);
        await _shop.ReceiveAsync(_apples, 1.5m, 1);
        var draft = await _shop.Owner.CreateDraftAsync(new Change("productTypes", "fruit", new { name = "Fruit", attributes = Array.Empty<object>() }));
        Assert.Contains("what they are sold by cannot change", Assert.Single(draft.Problems).Message);
    }

    private Task<Reply> ScanAsync(string code) => _shop.Owner.SendAsync(HttpMethod.Get, $"/api/counter-sales/scan?locationId={_shop.LocationId}&code={code}");

    private Task<decimal> StockAsync() => _shop.OnHandAsync(_apples);
}
