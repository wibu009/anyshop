using System.Net;
using AnyShop.Common.Application.Access;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Orders.Application.CounterSales.QuoteSale;
using AnyShop.Modules.Orders.Application.Customers;
using AnyShop.Modules.Orders.Application.Orders.GetOrder;

namespace AnyShop.IntegrationTests.Customers;

/// <summary>Rule 7.10: a customer earns points, spends them, and loses them again with goods that come back.</summary>
public sealed class PointTests : IAsyncLifetime
{
    private readonly Guid _mai = Guid.NewGuid();
    private Shop _shop = null!;
    private Guid _book;

    public async ValueTask InitializeAsync()
    {
        _shop = await Shop.StartAsync();
        _book = await _shop.AddBookAsync(stock: 50);
        // A point for every 10,000, and every point is worth 1,000.
        await _shop.SetAsync("points-amount", 10_000);
        await _shop.SetAsync("point-worth", 1_000);
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.Owner.SendAsync(HttpMethod.Put, $"/api/customers/{_mai}", new { name = "Mai", phone = "0912345678", creditLimit = 1_000_000 })).Status);
    }

    public ValueTask DisposeAsync() => _shop.DisposeAsync();

    [Fact]
    public async Task Points_are_earned_and_spent_and_a_return_takes_them_back()
    {
        var first = await SellOkAsync(240_000, quantity: 3);
        Assert.Equal((24L, 24L), (first.Points!.Earned, first.Points.Balance));

        // 20 points make two books for 160,000 cheaper, and only the rest earns new ones.
        var quote = (await _shop.PostAsync("/api/counter-sales/quote", new { locationId = _shop.LocationId, customerId = _mai, points = 20, lines = Lines(2) })).Read<QuoteResponse>();
        Assert.Equal((160_000m, 20_000m, 20_000m, 140_000m, 14L), (quote.Subtotal, quote.Discount, quote.PointsDiscount, quote.Total, quote.EarnsPoints));
        var second = await SellOkAsync(140_000, quantity: 2, points: 20);
        Assert.Equal(new OrderPoints(20, 20_000, 14, 18), second.Points);
        Assert.Equal([20_000m], second.Lines.Select(l => l.OrderDiscount));

        // One of the two comes back: half of the points of both kinds.
        Assert.Equal(HttpStatusCode.Created, (await _shop.ReturnPartAsync(second, 1)).Status);
        Assert.Equal((7L, 21L), await _shop.GetOrderAsync(second.Id) is { Points: { } half } ? (half.Earned, half.Balance) : default);
        Assert.Equal(HttpStatusCode.Created, (await _shop.ReturnPartAsync(second, 1)).Status);
        Assert.Equal(24, await BalanceAsync());

        // All points are spent, and then the goods that earned them come back.
        await SellOkAsync(56_000, points: 24);
        Assert.Equal(5, await BalanceAsync());
        Assert.Equal(HttpStatusCode.Created, (await _shop.ReturnPartAsync(first, 3)).Status);
        Assert.Equal(-19, await BalanceAsync());
        Assert.Equal("too_few_points", (await SellAsync(79_000, points: 1)).ErrorCode);
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task Points_can_pay_everything_and_never_more()
    {
        Assert.Equal(HttpStatusCode.NoContent, (await CorrectAsync(Guid.NewGuid(), 500)).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await SellAsync(0, points: 81)).Status);
        var free = await SellOkAsync(0, points: 80);
        Assert.Equal((0m, "Paid", 0L, 420L), (free.Total, free.PaymentStatus, free.Points!.Earned, free.Points.Balance));
        Assert.Equal(HttpStatusCode.Created, (await _shop.ReturnPartAsync(free, 1)).Status);
        Assert.Equal(500, await BalanceAsync());

        // They come after the discount of the cashier and do not count for its limit.
        await _shop.SetAsync("max-discount-percent", 10);
        var both = await SellOkAsync(22_000, points: 50, discount: new { percent = 10 });
        Assert.Equal((58_000m, 50_000m), (both.Discount, both.Points!.Discount));
        Assert.Equal(HttpStatusCode.BadRequest, (await SellAsync(18_000, points: 50, discount: new { percent = 15 })).Status);
        await _shop.CheckBooksAsync();
    }

    /// <summary>Not the same product, or the sales already wait for each other there.</summary>
    [Fact]
    public async Task Two_tills_cannot_spend_the_same_points()
    {
        await CorrectAsync(Guid.NewGuid(), 30);
        var other = await _shop.AddBookAsync(stock: 1);
        Task<Reply> SellAsync(Guid variantId) => _shop.PostAsync("/api/counter-sales", new
        {
            id = Guid.NewGuid(), locationId = _shop.LocationId, customerId = _mai, points = 30, expectedTotal = 50_000, lines = new[] { new { variantId, quantity = 1 } },
        });
        var replies = await _shop.Database.OverlapAsync($"SELECT 1 FROM customers WHERE id = '{_mai}' FOR UPDATE", () => SellAsync(_book), () => SellAsync(other));
        Assert.Single(replies, r => r.Status == HttpStatusCode.Created);
        Assert.Single(replies, r => r.ErrorCode == "too_few_points");
        Assert.Equal(5, await BalanceAsync());
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task An_exchange_moves_the_points_and_nobody_else_has_any()
    {
        var order = await SellOkAsync(80_000);
        var dear = await _shop.AddBookAsync(price: 120_000, stock: 2);
        var swapped = await _shop.PostAsync("/api/exchanges", new
        {
            id = Guid.NewGuid(), orderId = order.Id, expectedDifference = 40_000, lines = new[] { new { variantId = dear, quantity = 1 } },
            returnedLines = new[] { new { orderLineId = order.Lines[0].Id, quantity = 1, condition = "Resellable" } },
        });
        Assert.True(swapped.Status == HttpStatusCode.Created, swapped.Body);
        Assert.Equal(12, await BalanceAsync());

        Assert.Null((await _shop.SellOkAsync(_book)).Points);
        Assert.Contains("points", (await _shop.PostAsync("/api/counter-sales", new { id = Guid.NewGuid(), locationId = _shop.LocationId, points = 1, expectedTotal = 79_000, lines = Lines(1) })).Body);
        // Turned off, nobody earns or uses any, and goods still take their points back.
        await _shop.SetAsync("points-amount", 0);
        await _shop.SetAsync("point-worth", 0);
        Assert.Null((await SellOkAsync(80_000)).Points);
        Assert.Equal("points_off", (await SellAsync(79_000, points: 1)).ErrorCode);
        Assert.Equal(HttpStatusCode.Created, (await _shop.ReturnPartAsync(swapped.Read<OrderResponse>(), 1)).Status);
        Assert.Equal(0, await BalanceAsync());
    }

    [Fact]
    public async Task Corrections_have_a_reason_and_need_a_permission()
    {
        var id = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.BadRequest, (await CorrectAsync(id, 0)).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await CorrectAsync(id, 5, reason: " ")).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await CorrectAsync(id, 5)).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await CorrectAsync(id, 5)).Status);
        Assert.Equal("request_id_reused", (await CorrectAsync(id, 6)).ErrorCode);
        Assert.Equal("too_few_points", (await CorrectAsync(Guid.NewGuid(), -6)).ErrorCode);
        var history = await _shop.GetAsync<CustomerHistory>($"/api/customers/{_mai}");
        Assert.Equal((5L, "Corrected", "Welcome"), (history.Points, Assert.Single(history.PointMoves).Kind, history.PointMoves[0].Reason));
        var cashier = await _shop.AddStaffAsync([Permission.Sell]);
        Assert.Equal(HttpStatusCode.Forbidden, (await cashier.Client.SendAsync(HttpMethod.Post, $"/api/customers/{_mai}/points", new { id = Guid.NewGuid(), points = 1, reason = "x" })).Status);
    }

    private object[] Lines(decimal quantity) => [new { variantId = _book, quantity }];

    private Task<Reply> SellAsync(decimal total, decimal quantity = 1, long? points = null, object? discount = null) => _shop.PostAsync("/api/counter-sales", new
    {
        id = Guid.NewGuid(), locationId = _shop.LocationId, customerId = _mai, points, discount, expectedTotal = total, lines = Lines(quantity),
    });

    private async Task<OrderResponse> SellOkAsync(decimal total, decimal quantity = 1, long? points = null, object? discount = null)
    {
        var reply = await SellAsync(total, quantity, points, discount);
        Assert.True(reply.Status == HttpStatusCode.Created, reply.Body);
        return reply.Read<OrderResponse>();
    }

    private Task<Reply> CorrectAsync(Guid id, long points, string reason = "Welcome") => _shop.PostAsync($"/api/customers/{_mai}/points", new { id, points, reason });

    private async Task<long> BalanceAsync() => (await _shop.GetAsync<CustomerMatch>($"/api/customers/{_mai}/match")).Points;
}
