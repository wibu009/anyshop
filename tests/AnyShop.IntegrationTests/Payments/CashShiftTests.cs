using System.Net;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Orders.Application.Orders.GetOrder;
using AnyShop.Modules.Payments.Application.CashShifts;
using Npgsql;

namespace AnyShop.IntegrationTests.Payments;

public sealed class CashShiftTests : IAsyncLifetime
{
    private Shop _shop = null!;

    public async ValueTask InitializeAsync() => _shop = await Shop.StartAsync();

    public ValueTask DisposeAsync() => _shop.DisposeAsync();

    [Fact]
    public async Task Expected_cash_matches_the_sales_refunds_and_movements_of_the_shift()
    {
        var book = await _shop.AddBookAsync(stock: 10);
        var order = await _shop.SellOkAsync(book, quantity: 3, total: 240_000);
        var paid = await PayAsync(80_000, received: 100_000, book);
        Assert.Equal((100_000m, 20_000m), (paid.Payments[0].CashReceived, paid.Payments[0].Change));
        await _shop.ReturnPartAsync(order, 1);
        await MoveAsync("Added", 50_000);
        await MoveAsync("Removed", 200_000);

        var cash = (await _shop.GetShiftAsync()).Cash;
        Assert.Equal(new CashFlowResponse(1_000_000, 320_000, 80_000, 50_000, 200_000, 1_090_000), cash);

        var closed = (await CloseAsync(1_089_000, "A coin rolled away")).Read<CashShiftResponse>();
        Assert.Equal((false, -1_000m, 1_090_000m), (closed.IsOpen, closed.Difference, closed.Cash.Expected));
        Assert.Contains("difference -1000", await _shop.Owner.GetStringAsync("/api/audit-log", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Cash_without_an_open_shift_is_refused_and_a_later_refund_belongs_to_the_next_shift()
    {
        var book = await _shop.AddBookAsync(stock: 10);
        var order = await _shop.SellOkAsync(book);
        await CloseAsync(1_080_000);

        Assert.Equal("no_open_shift", (await _shop.SellAsync(Guid.NewGuid(), 80_000, (book, 1))).ErrorCode);
        Assert.Equal("no_open_shift", (await _shop.ReturnPartAsync(order, 1)).ErrorCode);
        Assert.Equal(9, await _shop.OnHandAsync(book));

        var next = await _shop.OpenShiftAsync("Main", 50_000);
        Assert.Equal("not_enough_cash", (await _shop.ReturnPartAsync(order, 1)).ErrorCode);
        await MoveAsync("Added", 30_000, next);
        Assert.Equal(HttpStatusCode.Created, (await _shop.ReturnPartAsync(order, 1)).Status);

        Assert.Equal((0m, 80_000m), ((await _shop.GetShiftAsync(next)).Cash.Expected, (await _shop.GetShiftAsync(next)).Cash.Refunds));
        Assert.Equal((0m, 1_080_000m), ((await _shop.GetShiftAsync()).Cash.Refunds, (await _shop.GetShiftAsync()).Cash.Expected));
    }

    /// <summary>A sale that is on its way when the shift closes counts either in this shift or not at all.</summary>
    [Fact]
    public async Task Closing_waits_for_running_sales_and_later_ones_are_refused()
    {
        var book = await _shop.AddBookAsync(stock: 40);
        for (var round = 0; round < 8; round++)
        {
            var shift = round == 0 ? _shop.ShiftId : await _shop.OpenShiftAsync("Main", 0);
            var sales = Enumerable.Range(0, 4).Select(_ => Task.Run(() => _shop.SellAsync(Guid.NewGuid(), 80_000, (book, 1)))).ToList();
            var closing = Task.Run(() => CloseAsync(0, shift: shift));
            await Task.WhenAll([.. sales, closing]);

            var closed = await _shop.GetShiftAsync(shift);
            var recorded = await _shop.Database.QueryAsync<decimal>($"SELECT coalesce(sum(amount), 0) FROM payments WHERE cash_shift_id = '{shift}'");
            Assert.Equal(recorded, closed.Cash.Sales);
            Assert.Equal(-closed.Difference, closed.Cash.OpeningFloat + recorded);
            Assert.All(sales, s => Assert.True(s.Result.Status == HttpStatusCode.Created || s.Result.ErrorCode is "no_open_shift" or "shift_closed", s.Result.Body));
        }
    }

    [Fact]
    public async Task Closing_overlaps_with_a_sale_that_already_holds_the_shift()
    {
        var book = await _shop.AddBookAsync(stock: 1);
        await _shop.Database.ExecuteAsync(
            """
            CREATE FUNCTION slow() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN PERFORM pg_sleep(1.5); RETURN NULL; END $$;
            CREATE TRIGGER slow AFTER INSERT ON payments FOR EACH ROW EXECUTE FUNCTION slow();
            """);
        var sale = Task.Run(() => _shop.SellAsync(Guid.NewGuid(), 80_000, (book, 1)));
        while (await _shop.Database.QueryAsync<long>("SELECT count(*) FROM pg_stat_activity WHERE datname = current_database() AND wait_event = 'PgSleep'") == 0)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        var closed = (await CloseAsync(1_080_000)).Read<CashShiftResponse>();

        Assert.Equal(HttpStatusCode.Created, (await sale).Status);
        Assert.Equal((0m, 80_000m), (closed.Difference, closed.Cash.Sales));
    }

    [Fact]
    public async Task Two_registers_work_side_by_side_and_the_sale_says_which_one()
    {
        var book = await _shop.AddBookAsync(stock: 5);
        var second = await _shop.OpenShiftAsync("Second", 0);

        Assert.Contains("Choose one", (await _shop.SellAsync(Guid.NewGuid(), 80_000, (book, 1))).Body);
        await PayAsync(80_000, null, book, second);
        await _shop.PostAsync($"/api/cash-shifts/{_shop.ShiftId}/close", new { countedCash = 1_000_000 });
        // The screen still shows the drawer that is closed now. The cash must not go to the other one.
        var stale = await Orders.PricingTests.SellAsync(
            _shop, 80_000, new { lines = new[] { new { variantId = book, quantity = 1 } }, cashShiftId = _shop.ShiftId });
        Assert.Equal("shift_closed", stale.ErrorCode);

        Assert.Equal((80_000m, 1_000_000m), ((await _shop.GetShiftAsync(second)).Cash.Expected, (await _shop.GetShiftAsync()).Cash.Expected));
    }

    [Fact]
    public async Task A_register_has_one_open_shift_even_when_two_people_open_it_at_once()
    {
        await CloseAsync(1_000_000);
        var replies = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => _shop.PostAsync(
            "/api/cash-shifts", new { id = Guid.NewGuid(), locationId = _shop.LocationId, openingFloat = 0 })));
        Assert.Single(replies, r => r.Status == HttpStatusCode.Created);
        Assert.Equal(4, replies.Count(r => r.ErrorCode == "register_in_use"));

        var sameDrawer = await _shop.PostAsync(
            "/api/cash-shifts", new { id = Guid.NewGuid(), locationId = _shop.LocationId, register = "MAIN", openingFloat = 0 });
        Assert.Equal("register_in_use", sameDrawer.ErrorCode);
    }

    [Fact]
    public async Task A_closed_shift_never_changes_and_repeating_a_request_does_nothing_new()
    {
        var movement = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.Created, (await MoveAsync("Added", 10_000, id: movement)).Status);
        Assert.Equal(HttpStatusCode.OK, (await MoveAsync("Added", 10_000, id: movement)).Status);
        Assert.Equal("request_id_reused", (await MoveAsync("Added", 20_000, id: movement)).ErrorCode);
        Assert.Equal("not_enough_cash", (await MoveAsync("Removed", 1_010_001)).ErrorCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await MoveAsync("Removed", 0)).Status);

        Assert.Equal(HttpStatusCode.OK, (await CloseAsync(1_010_000)).Status);
        Assert.Equal(HttpStatusCode.OK, (await CloseAsync(1_010_000)).Status);
        Assert.Equal("shift_closed", (await CloseAsync(5)).ErrorCode);
        Assert.Equal("shift_closed", (await MoveAsync("Added", 1)).ErrorCode);
        foreach (var sql in new[] { "UPDATE cash_shifts SET counted_cash = 5", "DELETE FROM cash_shifts" })
        {
            await Assert.ThrowsAsync<PostgresException>(() => _shop.Database.ExecuteAsync(sql));
        }
    }

    [Fact]
    public async Task Too_little_cash_from_the_customer_is_refused()
    {
        var book = await _shop.AddBookAsync(stock: 1);
        var reply = await Orders.PricingTests.SellAsync(_shop, 80_000, new { lines = new[] { new { variantId = book, quantity = 1 } }, cashReceived = 79_999 });
        Assert.Equal(HttpStatusCode.BadRequest, reply.Status);
        Assert.Equal(1, await _shop.OnHandAsync(book));
    }

    private async Task<OrderResponse> PayAsync(decimal total, decimal? received, Guid book, Guid? shift = null)
    {
        var reply = await Orders.PricingTests.SellAsync(
            _shop, total, new { lines = new[] { new { variantId = book, quantity = 1 } }, cashReceived = received, cashShiftId = shift });
        Assert.True(reply.Status == HttpStatusCode.Created, reply.Body);
        return reply.Read<OrderResponse>();
    }

    private Task<Reply> MoveAsync(string kind, decimal amount, Guid? shift = null, Guid? id = null) =>
        _shop.PostAsync("/api/cash-movements", new { id = id ?? Guid.NewGuid(), cashShiftId = shift ?? _shop.ShiftId, kind, amount, reason = "Bank" });

    private Task<Reply> CloseAsync(decimal countedCash, string? note = null, Guid? shift = null) =>
        _shop.PostAsync($"/api/cash-shifts/{shift ?? _shop.ShiftId}/close", new { countedCash, note });
}
