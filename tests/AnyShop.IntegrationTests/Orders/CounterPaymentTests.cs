using System.Net;
using AnyShop.Common.Application.Access;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Accounting.Application.Books;
using AnyShop.Modules.Orders.Application.CounterSales.GetTransferAccount;
using AnyShop.Modules.Orders.Application.Orders.GetOrder;
using AnyShop.Modules.Orders.Application.Orders.GetOwedSales;
using AnyShop.Modules.Payments.Application.Reports.GetMoneyReport;

namespace AnyShop.IntegrationTests.Orders;

/// <summary>Bank transfers at the counter, alone or together with cash, and everything that has to know about them.</summary>
public sealed class CounterPaymentTests : IAsyncLifetime
{
    private Shop _shop = null!;

    public async ValueTask InitializeAsync() => _shop = await Shop.StartAsync();

    public ValueTask DisposeAsync() => _shop.DisposeAsync();

    [Fact]
    public async Task A_transfer_never_lands_in_the_drawer_but_in_the_shift_the_reports_and_the_books()
    {
        var book = await _shop.AddBookAsync(stock: 9);
        var id = Guid.NewGuid();
        var replies = await _shop.Database.OverlapAsync($"SELECT 1 FROM variants WHERE id = '{book}' FOR UPDATE",
            () => SellAsync(book, 30_000, id: id, cashReceived: 100_000), () => SellAsync(book, 30_000, id: id, cashReceived: 100_000));
        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Created], replies.Select(r => r.Status).Order());
        Assert.Equal("request_id_reused", (await SellAsync(book, 40_000, id: id, cashReceived: 100_000)).ErrorCode);
        Assert.Equal(HttpStatusCode.Created, (await SellAsync(book, 80_000)).Status);

        var order = await _shop.GetOrderAsync(id);
        Assert.Equal(("Paid", "Completed", 0m), (order.PaymentStatus, order.Status, order.Owed));
        Assert.Equal([("BankTransfer", 30_000m, null, "POSABC"), ("Cash", 50_000m, 50_000m, null)],
            order.Payments.OrderBy(p => p.Method).Select(p => (p.Method, p.Amount, p.Change, p.Reference)));

        var shift = await _shop.GetShiftAsync();
        Assert.Equal((50_000m, 1_050_000m, 110_000m), (shift.Cash.Sales, shift.Cash.Expected, shift.Transfers));
        var money = (await _shop.GetAsync<MoneyReport>("/api/reports/money")).Methods!;
        Assert.Equal([("BankTransfer", 110_000m), ("Cash", 50_000m)], money.Select(m => (m.Method, m.Received)).Order());
        var books = await _shop.GetAsync<BooksResponse>("/api/books?pack=international");
        Assert.Equal(1_050_000, books.Sheets.Single(s => s.Title == "Cash book").Totals[^1].Number);
        Assert.Equal(110_000, books.Sheets.Single(s => s.Title == "Bank book").Totals[^1].Number);

        // The shift is counted without it.
        Assert.Equal(HttpStatusCode.OK, (await _shop.PostAsync($"/api/cash-shifts/{_shop.ShiftId}/close", new { countedCash = 1_050_000 })).Status);
        Assert.Equal(0, (await _shop.GetShiftAsync()).Difference);

        // Without a drawer, only a transfer works.
        Assert.Equal(HttpStatusCode.Conflict, (await SellAsync(book, 30_000)).Status);
        Assert.Equal(HttpStatusCode.Created, (await SellAsync(book, 80_000)).Status);
        Assert.Equal(110_000, (await _shop.GetShiftAsync()).Transfers);
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task Only_who_may_look_at_the_bank_account_takes_transfers()
    {
        Assert.Null((await _shop.GetAsync<TransferAccountResponse>("/api/counter-sales/transfer-account")).Account);
        await _shop.OpenWebShopAsync();
        var book = await _shop.AddBookAsync(stock: 5);
        Assert.All([await SellAsync(book, 80_001), await SellAsync(book, 0), await SellAsync(book, -1), await SellAsync(book, 0.5m)],
            r => Assert.Equal(HttpStatusCode.BadRequest, r.Status));

        var cashier = (await _shop.AddStaffAsync([Permission.Sell])).Client;
        Assert.Equal(HttpStatusCode.Forbidden, (await SellAsync(book, 80_000, cashier)).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await cashier.SendAsync(HttpMethod.Get, "/api/counter-sales/transfer-account")).Status);
        Assert.Equal(HttpStatusCode.Created, (await SellAsync(book, null, cashier)).Status);
        var trusted = (await _shop.AddStaffAsync([Permission.Sell, Permission.TakeTransfers])).Client;
        Assert.Equal(HttpStatusCode.Created, (await SellAsync(book, 80_000, trusted)).Status);
        Assert.Equal("0011012345678", (await trusted.SendAsync(HttpMethod.Get, "/api/counter-sales/transfer-account")).Read<TransferAccountResponse>().Account!.AccountNumber);
        Assert.Equal(3, await _shop.OnHandAsync(book));
    }

    /// <summary>The money goes back the way it came, with the same second person as for an online order (rule 6.6).</summary>
    [Fact]
    public async Task A_counter_sale_is_paid_back_to_a_bank_account()
    {
        var book = await _shop.AddBookAsync(stock: 5);
        var order = (await SellAsync(book, 80_000)).Read<OrderResponse>();
        var back = await _shop.PostAsync("/api/returns", new
        {
            id = Guid.NewGuid(), orderId = order.Id, refundLater = true, lines = new[] { new { orderLineId = order.Lines[0].Id, quantity = 1, condition = "Resellable" } },
        });
        Assert.True(back.Status == HttpStatusCode.Created, back.Body);
        Assert.Equal((80_000m, "Paid"), ((await _shop.GetOrderAsync(order.Id)).Owed, (await _shop.GetOrderAsync(order.Id)).PaymentStatus));

        var request = Guid.NewGuid();
        Assert.Equal("refund_too_large", (await AskAsync(Guid.NewGuid(), 80_001)).ErrorCode);
        Assert.Equal(HttpStatusCode.OK, (await AskAsync(request, 80_000)).Status);
        Assert.Equal((80_000m, true), (Assert.Single(await OwedAsync()).Owed, (await OwedAsync())[0].IsRefundWaiting));
        await _shop.Owner.ConfirmAsync();
        Assert.Equal("refund_open", (await _shop.PostAsync($"/api/online-orders/{order.Id}/remove-contact", new { })).ErrorCode);

        var boss = (await _shop.AddStaffAsync([Permission.ApproveRefunds])).Client;
        Assert.Equal(HttpStatusCode.OK, (await boss.SendAsync(HttpMethod.Post, $"/api/refund-requests/{request}/approve")).Status);
        var after = await _shop.GetOrderAsync(order.Id);
        Assert.Equal((0m, "Refunded", "BankTransfer", "998877 at Bank"), (after.Owed, after.PaymentStatus, after.Refunds.Single().Method, after.RefundRequests.Single().Destination));
        Assert.Empty(await OwedAsync());
        Assert.Equal(1_000_000, (await _shop.GetShiftAsync()).Cash.Expected);

        // The bank account of the customer can be removed like that of an online order (rule 10.2).
        await _shop.Owner.ConfirmAsync();
        var removed = await _shop.PostAsync($"/api/online-orders/{order.Id}/remove-contact", new { });
        Assert.True(removed.Status == HttpStatusCode.OK, removed.Body);
        Assert.Equal("", (await _shop.GetOrderAsync(order.Id)).RefundRequests.Single().Destination);
        await _shop.CheckBooksAsync();

        Task<Reply> AskAsync(Guid id, decimal amount) => _shop.PostAsync("/api/refund-requests", new { id, orderId = order.Id, amount, destination = "998877 at Bank" });
        async Task<List<OwedSale>> OwedAsync() => await _shop.GetAsync<List<OwedSale>>("/api/orders/owed");
    }

    /// <summary>One person alone could otherwise invent a transfer and take the cash.</summary>
    [Fact]
    public async Task Whoever_records_a_transfer_does_not_pay_it_back_in_cash()
    {
        var book = await _shop.AddBookAsync(stock: 9);
        var cashier = (await _shop.AddStaffAsync([Permission.Sell, Permission.TakeTransfers, Permission.TakeReturns])).Client;
        var other = (await _shop.AddStaffAsync([Permission.TakeReturns])).Client;
        async Task<OrderResponse> BuyAsync(decimal? transfer) => (await SellAsync(book, transfer, cashier)).Read<OrderResponse>();
        Task<Reply> BackAsync(HttpClient who, OrderResponse order, bool refundLater = false) => who.SendAsync(HttpMethod.Post, "/api/returns", new
        {
            id = Guid.NewGuid(), orderId = order.Id, refundLater, lines = new[] { new { orderLineId = order.Lines[0].Id, quantity = 1, condition = "Resellable" } },
        });
        Task<Reply> SwapAsync(OrderResponse order) => cashier.SendAsync(HttpMethod.Post, "/api/exchanges", new
        {
            id = Guid.NewGuid(), orderId = order.Id, expectedDifference = 0, lines = new[] { new { variantId = book, quantity = 1 } },
            returnedLines = new[] { new { orderLineId = order.Lines[0].Id, quantity = 1, condition = "Resellable" } },
        });

        var order = await BuyAsync(80_000);
        Assert.Equal("own_transfer", (await BackAsync(cashier, order)).ErrorCode);
        Assert.Equal("own_transfer", (await BackAsync(cashier, await BuyAsync(30_000))).ErrorCode);
        Assert.Equal(HttpStatusCode.Created, (await BackAsync(cashier, await BuyAsync(null))).Status);
        // Exchanging it in between does not help, but cash stays cash.
        Assert.Equal("own_transfer", (await BackAsync(cashier, (await SwapAsync((await SwapAsync(order)).Read<OrderResponse>())).Read<OrderResponse>())).ErrorCode);
        Assert.Equal(HttpStatusCode.Created, (await BackAsync(cashier, (await SwapAsync(await BuyAsync(null))).Read<OrderResponse>())).Status);
        Assert.Equal(HttpStatusCode.Created, (await BackAsync(other, await BuyAsync(80_000))).Status);

        // The way that always works: the customer gets a transfer, and somebody else approves it.
        var later = await BuyAsync(80_000);
        Assert.Equal(HttpStatusCode.Created, (await BackAsync(cashier, later, refundLater: true)).Status);
        Assert.Equal(HttpStatusCode.OK, (await cashier.SendAsync(HttpMethod.Post, "/api/refund-requests", new { id = Guid.NewGuid(), orderId = later.Id, amount = 80_000, destination = "1" })).Status);
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task An_exchange_and_an_order_that_is_picked_up_can_be_paid_by_transfer()
    {
        await _shop.OpenWebShopAsync();
        var (cheap, dear) = (await _shop.AddBookAsync(stock: 5), await _shop.AddBookAsync(price: 100_000, stock: 5));
        var old = await _shop.SellOkAsync(cheap);
        var exchange = await _shop.PostAsync("/api/exchanges", new
        {
            id = Guid.NewGuid(), orderId = old.Id, expectedDifference = 20_000, transfer = new { amount = 15_000 },
            returnedLines = new[] { new { orderLineId = old.Lines[0].Id, quantity = 1, condition = "Resellable" } }, lines = new[] { new { variantId = dear, quantity = 1 } },
        });
        Assert.True(exchange.Status == HttpStatusCode.Created, exchange.Body);
        Assert.Equal([("BankTransfer", 15_000m), ("Cash", 5_000m), ("Exchange", 80_000m)], exchange.Read<OrderResponse>().Payments.Select(p => (p.Method, p.Amount)).Order());

        var web = await _shop.PlaceOkAsync(80_000, [(cheap, 1)], delivery: "Pickup");
        var handedOver = await _shop.PostAsync($"/api/online-orders/{web.Id}/hand-over", new { expectedAmount = 80_000, transfer = new { amount = 80_000, reference = "POSXYZ" } });
        Assert.True(handedOver.Status == HttpStatusCode.OK, handedOver.Body);
        Assert.Equal(("Completed", "Paid", "BankTransfer"), (handedOver.Read<OrderResponse>().Status, handedOver.Read<OrderResponse>().PaymentStatus, handedOver.Read<OrderResponse>().Payments.Single().Method));
        var shift = await _shop.GetShiftAsync();
        Assert.Equal((85_000m, 95_000m), (shift.Cash.Sales, shift.Transfers));
        await _shop.CheckBooksAsync();
    }

    private Task<Reply> SellAsync(Guid variantId, decimal? transfer, HttpClient? client = null, Guid? id = null, decimal? cashReceived = null) =>
        (client ?? _shop.Owner).SendAsync(HttpMethod.Post, "/api/counter-sales", new
        {
            id = id ?? Guid.NewGuid(), locationId = _shop.LocationId, expectedTotal = 80_000, lines = new[] { new { variantId, quantity = 1 } }, cashReceived,
            transfer = transfer is null ? null : new { amount = transfer, reference = "POSABC" },
        });
}
