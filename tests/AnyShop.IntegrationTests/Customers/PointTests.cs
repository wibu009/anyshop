using System.Net;
using System.Text.Json;
using AnyShop.Common.Application.Access;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Identity.Application.Staff.GetAccountWork;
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

    /// <summary>Otherwise somebody gets points back for goods that cost nothing, and points are worth money.</summary>
    [Theory]
    [InlineData(0, 50, 150)]
    [InlineData(1, 100, 150)]
    public async Task Every_line_gives_back_the_points_that_it_took(int first, long after, long atTheEnd)
    {
        await CorrectAsync(Guid.NewGuid(), 150);
        var dear = await _shop.AddBookAsync(price: 100_000, stock: 5);
        var reply = await _shop.PostAsync("/api/counter-sales", new
        {
            id = Guid.NewGuid(), locationId = _shop.LocationId, customerId = _mai, points = 150, expectedTotal = 0,
            lines = new object[] { new { variantId = dear, quantity = 1, discount = new { percent = 50 } }, new { variantId = dear, quantity = 1 } },
        });
        Assert.True(reply.Status == HttpStatusCode.Created, reply.Body);
        var order = reply.Read<OrderResponse>();
        Assert.Equal(HttpStatusCode.Created, (await _shop.ReturnPartAsync(order, 1, line: first)).Status);
        Assert.Equal(after, await BalanceAsync());
        Assert.Equal(HttpStatusCode.Created, (await _shop.ReturnPartAsync(order, 1, line: 1 - first)).Status);
        Assert.Equal(atTheEnd, await BalanceAsync());
        await _shop.CheckBooksAsync();
    }

    /// <summary>Tax comes on top of what is left after the points.</summary>
    [Fact]
    public async Task Points_make_the_tax_smaller()
    {
        await _shop.SetAsync("prices-include-tax", false);
        await _shop.Owner.PublishAsync(new Change("productTypes", "book", new { name = "Book", taxRate = 10, attributes = new[] { new { key = "a1", name = "Author", kind = "Text", required = true } } }));
        await CorrectAsync(Guid.NewGuid(), 30);
        var order = await SellOkAsync(55_000, points: 30);
        Assert.Equal((5_000m, 5L), (order.Tax, order.Points!.Earned));
        Assert.Equal(HttpStatusCode.BadRequest, (await SellAsync(0, points: 5, discount: new { percent = 100 })).Status);
        await _shop.CheckBooksAsync();
    }

    /// <summary>The owner hears about points, and not about discounts that nobody gave.</summary>
    [Fact]
    public async Task What_an_account_did_tells_points_from_discounts()
    {
        await CorrectAsync(Guid.NewGuid(), 40);
        await SellOkAsync(50_000, points: 30);
        var me = (await _shop.GetAsync<JsonElement>("/api/auth/me")).GetProperty("id").GetGuid();
        var figures = (await _shop.GetAsync<AccountWorkResponse>($"/api/accounts/{me}/work?days=1")).Figures.ToDictionary(f => f.Name, f => (f.Count, f.Amount));
        Assert.Equal(((0, 0m), (1, 30_000m), (1, 40_000m)), (figures["Discounts by hand"], figures["Points of customers used"], figures["Points given to customers"]));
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
        // Nobody changes a correction, and only its reason goes away when the customer asks for it.
        await Assert.ThrowsAnyAsync<Exception>(() => _shop.Database.ExecuteAsync("UPDATE point_moves SET points = 9, reason = NULL"));
        await Assert.ThrowsAnyAsync<Exception>(() => _shop.Database.ExecuteAsync("DELETE FROM point_moves"));
        await _shop.Owner.ConfirmAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync($"/api/customers/{_mai}/remove", new { })).Status);
        Assert.Equal((5L, null), (await _shop.GetAsync<CustomerHistory>($"/api/customers/{_mai}")).PointMoves.Select(m => (m.Points, m.Reason)).Single());
        Assert.Equal(0, await _shop.CountAsync("audit_entries", "row(audit_entries.*)::text LIKE '%Welcome%'"));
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
