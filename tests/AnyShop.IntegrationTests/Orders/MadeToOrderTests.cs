using System.Net;
using System.Text.Json;
using AnyShop.IntegrationTests.Abstractions;

namespace AnyShop.IntegrationTests.Orders;

/// <summary>Rule 2.13: a coffee is made when somebody orders it. It is sold like everything else and never touches the stock.</summary>
public sealed class MadeToOrderTests : IAsyncLifetime
{
    private Shop _shop = null!;
    private Guid _coffee;

    public async ValueTask InitializeAsync()
    {
        _shop = await Shop.StartAsync();
        _coffee = await _shop.AddCoffeeAsync();
    }

    public ValueTask DisposeAsync() => _shop.DisposeAsync();

    [Fact]
    public async Task It_is_sold_together_with_goods_and_comes_back_without_stock()
    {
        var book = await _shop.AddBookAsync(stock: 2);
        var sale = await _shop.SellAsync(Guid.NewGuid(), 80_000 + (50 * 30_000), (book, 1), (_coffee, 50));
        Assert.True(sale.Status == HttpStatusCode.Created, sale.Body);
        Assert.Equal((1, 0), (await _shop.OnHandAsync(book), await _shop.OnHandAsync(_coffee)));

        var order = await _shop.SellOkAsync(_coffee, 2, 60_000);
        Assert.Equal(HttpStatusCode.Created, (await _shop.ReturnPartAsync(order, 1)).Status);
        var changed = await _shop.PostAsync("/api/exchanges", new
        {
            id = Guid.NewGuid(), orderId = order.Id, returnedLines = new[] { new { orderLineId = order.Lines[0].Id, quantity = 1, condition = "Resellable" } },
            lines = new[] { new { variantId = _coffee, quantity = 2 } }, expectedDifference = 30_000,
        });
        Assert.True(changed.Status == HttpStatusCode.Created, changed.Body);
        Assert.Equal(0, await _shop.CountAsync("stock_movements", $"variant_id = '{_coffee}'"));
        Assert.Equal(0, await _shop.CountAsync("stock_levels", $"variant_id = '{_coffee}'"));
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task The_web_shop_never_sells_it_out()
    {
        await _shop.OpenWebShopAsync();
        var book = await _shop.AddBookAsync(stock: 1);
        var product = (await _shop.GetAsync<JsonElement>("/api/web-shop/products?inStock=true")).GetProperty("products").EnumerateArray().Select(p => p.GetProperty("name").GetString());
        Assert.Contains("Coffee", product);

        var delivered = await _shop.PlaceOkAsync(140_000, [(book, 1), (_coffee, 2)], delivery: "PickUp");
        Assert.Equal(1, await _shop.CountAsync("stock_reservations"));
        await _shop.CheckBooksAsync();
        var handed = await _shop.PostAsync($"/api/online-orders/{delivered.Id}/hand-over", new { expectedAmount = 140_000 });
        Assert.True(handed.Status == HttpStatusCode.OK, handed.Body);

        var cancelled = await _shop.PlaceOkAsync(60_000, [(_coffee, 2)], delivery: "PickUp");
        Assert.True((int)(await _shop.PostAsync($"/api/online-orders/{cancelled.Id}/cancel", new { reason = "Test" })).Status < 300);
        Assert.Equal(0, await _shop.CountAsync("stock_movements", $"variant_id = '{_coffee}'"));
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task Everything_about_stock_refuses_it()
    {
        var elsewhere = await _shop.AddLocationAsync();
        var supplierId = JsonDocument.Parse((await _shop.PostAsync("/api/suppliers", new { name = "Market" })).Body).RootElement.GetProperty("id").GetGuid();
        var line = new[] { new { variantId = _coffee, quantity = 1 } };
        foreach (var reply in new[]
        {
            await _shop.ReceiveAsync(_coffee, 1, 1),
            await _shop.PostAsync("/api/stock-counts", new { id = Guid.NewGuid(), locationId = _shop.LocationId, variantIds = new[] { _coffee } }),
            await _shop.PostAsync("/api/stock-write-offs", new { id = Guid.NewGuid(), locationId = _shop.LocationId, reason = "Lost", lines = line }),
            await _shop.PostAsync("/api/stock-transfers", new { id = Guid.NewGuid(), fromId = _shop.LocationId, toId = elsewhere, lines = line }),
            await _shop.PostAsync("/api/supplier-returns", new { id = Guid.NewGuid(), supplierId, locationId = _shop.LocationId, lines = line }),
        })
        {
            Assert.True(reply.Status == HttpStatusCode.BadRequest && reply.Body.Contains("has no stock"), $"{reply.Status} {reply.Body}");
        }
    }

    [Fact]
    public async Task What_was_sold_without_stock_cannot_get_one()
    {
        static object Type(string mode) => new { name = "Drink", trackingMode = mode, attributes = Array.Empty<object>() };
        await _shop.AddTypeAsync("drink", Type("Quantity"));
        await _shop.AddTypeAsync("drink", Type("None"));
        await _shop.SellOkAsync(_coffee, total: 30_000);
        var draft = await _shop.Owner.CreateDraftAsync(new Change("productTypes", "drink", Type("Quantity")));
        Assert.Contains("sold without stock", Assert.Single(draft.Problems).Message);
    }

    /// <summary>Otherwise a coffee could be sold without stock while its type begins to count.</summary>
    [Fact]
    public async Task A_sale_and_a_type_that_begins_to_count_take_turns()
    {
        var draft = await _shop.Owner.CreateDraftAsync(new Change("productTypes", "drink", new { name = "Drink", trackingMode = "Quantity", attributes = Array.Empty<object>() }));
        await _shop.Owner.DraftActionAsync(draft, "approve");
        var replies = await _shop.Database.OverlapAsync($"SELECT 1 FROM variants WHERE id = '{_coffee}' FOR UPDATE",
            () => _shop.SellAsync(Guid.NewGuid(), 30_000, (_coffee, 1)), () => _shop.Owner.DraftActionAsync(draft, "publish"));
        Assert.Single(replies, r => (int)r.Status < 300);
        Assert.Equal(0, await _shop.CountAsync("stock_movements"));
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task What_nobody_accepted_and_what_comes_back_broken_moves_nothing()
    {
        await _shop.OpenWebShopAsync();
        var sent = await _shop.PlaceOkAsync(60_000, [(_coffee, 2)]);
        var shipment = await _shop.SendAsync(sent);
        Assert.True((int)(await _shop.ReportAsync(shipment, "Failed", "Nobody at home")).Status < 300);
        var line = (await _shop.GetOrderAsync(sent)).Lines[0].Id;
        var back = await _shop.PostAsync($"/api/shipments/{shipment}/came-back", new { id = Guid.NewGuid(), lines = new[] { new { orderLineId = line, quantity = 2, condition = "Resellable" } } });
        Assert.True((int)back.Status < 300, back.Body);

        var order = await _shop.SellOkAsync(_coffee, total: 30_000);
        var broken = await _shop.PostAsync("/api/returns", new
        {
            id = Guid.NewGuid(), orderId = order.Id, lines = new[] { new { orderLineId = order.Lines[0].Id, quantity = 1, condition = "Damaged" } },
        });
        Assert.True(broken.Status == HttpStatusCode.Created, broken.Body);
        Assert.Equal(0, await _shop.CountAsync("stock_movements"));
        await _shop.CheckBooksAsync();
    }
}
