using System.Net;
using AnyShop.Common.Application.Access;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Accounting.Application.Books;
using AnyShop.Modules.Accounting.Application.Money;
using AnyShop.Modules.Orders.Application.Customers;
using AnyShop.Modules.Orders.Application.Orders.GetOrder;

namespace AnyShop.IntegrationTests.Customers;

/// <summary>The milestone 23 acceptance check: one history for the counter and the web shop, paying later, and being forgotten.</summary>
public sealed class CustomerTests : IAsyncLifetime
{
    private readonly Guid _lan = Guid.NewGuid();
    private Shop _shop = null!;
    private SoftwareAuthenticator _device = null!;

    public async ValueTask InitializeAsync()
    {
        _shop = await Shop.StartAsync();
        _device = await _shop.OpenWebShopAsync();
        await OkAsync(SaveAsync(_shop.Owner, _lan, "Lan Nguyen", "+84 912 345 678", limit: 200_000));
    }

    public ValueTask DisposeAsync() => _shop.DisposeAsync();

    [Fact]
    public async Task One_person_buys_everywhere_pays_later_brings_goods_back_and_is_forgotten()
    {
        var book = await _shop.AddBookAsync(stock: 20);
        var web = await _shop.PlaceOkAsync(80_000, [(book, 1)], delivery: "Pickup", phone: "0912345678");
        await _shop.PlaceOkAsync(80_000, [(book, 1)], phone: "0912345679");
        // 240,000 in all: 100,000 in cash, 140,000 another time.
        var id = Guid.NewGuid();
        await OkAsync(SellAsync(book, 3, 240_000, later: 140_000, id: id));
        await OkAsync(SellAsync(book, 3, 240_000, later: 140_000, id: id));
        Assert.Equal("request_id_reused", (await SellAsync(book, 3, 240_000, later: 100_000, id: id)).ErrorCode);
        var order = await _shop.GetOrderAsync(id);
        Assert.Equal(("Confirmed", "PartiallyPaid", 140_000m, 0m, "Lan Nguyen"), (order.Status, order.PaymentStatus, order.Due, order.Owed, order.Customer!.Name));
        Assert.Equal(1_100_000, (await _shop.GetShiftAsync()).Cash.Expected);

        var history = await HistoryAsync();
        Assert.Equal([("Counter", 140_000m), ("Online", 0m)], history.Orders.Select(o => (o.Channel, o.Due)));
        Assert.Equal((140_000m, 2), (history.Customer.Due, history.OrderCount));
        var found = Assert.Single(await FindAsync(_shop.Owner, "345 678"));
        Assert.Equal((140_000m, 60_000m), (found.Due, found.CreditLeft));
        Assert.Equal(_lan, Assert.Single(await FindAsync(_shop.Owner, "nguy")).Id);
        Assert.Empty(await FindAsync(_shop.Owner, "n"));

        // One book back pays for itself: no cash moves, and the debt gets smaller.
        var back = await _shop.ReturnPartAsync(order, 1);
        Assert.True(back.Status == HttpStatusCode.Created, back.Body);
        Assert.Equal((60_000m, 0), (back.Read<OrderResponse>().Due, back.Read<OrderResponse>().Refunds.Count));
        // The second one is worth more than what is left to pay, so the customer gets the rest.
        back = await _shop.ReturnPartAsync(order, 1);
        Assert.Equal((0m, 0m, 20_000m, "Completed"), back.Read<OrderResponse>() is var o ? (o.Due, o.Owed, o.Refunds.Sum(r => r.Amount), o.Status) : default);
        Assert.Equal(1_080_000, (await _shop.GetShiftAsync()).Cash.Expected);

        // Nobody is forgotten while something is open.
        await _shop.Owner.ConfirmAsync(_device);
        Assert.Equal("order_open", (await RemoveAsync()).ErrorCode);
        var paid = await _shop.PostAsync($"/api/online-orders/{web.Id}/hand-over", new { expectedAmount = 80_000 });
        Assert.True(paid.Status == HttpStatusCode.OK, paid.Body);
        await OkAsync(SellAsync(book, 1, 80_000, later: 80_000));
        Assert.Equal("customer_owes", (await RemoveAsync()).ErrorCode);
        await OkAsync(PayAsync(80_000));
        await OkAsync(RemoveAsync());
        Assert.Equal(0, await _shop.CountAsync("customers", "name LIKE 'Lan%' OR phone <> '' OR phone_key <> ''"));
        Assert.Equal(1, await _shop.CountAsync("order_contacts", "phone <> ''"));
        Assert.Equal("Removed", (await _shop.GetOrderAsync(id)).Customer!.Name);
        Assert.Empty(await FindAsync(_shop.Owner, "Removed"));
        Assert.Equal(HttpStatusCode.BadRequest, (await SellAsync(book, 1, 80_000)).Status);
        // The number is free for somebody else.
        await OkAsync(SaveAsync(_shop.Owner, Guid.NewGuid(), "Lan", "0912345678"));
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task The_oldest_goods_are_paid_first_and_every_book_agrees()
    {
        var book = await _shop.AddBookAsync(stock: 20);
        var (first, second) = (Guid.NewGuid(), Guid.NewGuid());
        await OkAsync(SellAsync(book, 1, 80_000, later: 80_000, id: first));
        _shop.Factory.Clock.Skip(TimeSpan.FromMinutes(1));
        await OkAsync(SellAsync(book, 1, 80_000, later: 80_000, id: second));
        var list = await _shop.GetAsync<CustomersResponse>("/api/customers?owing=true");
        Assert.Equal((160_000m, 160_000m), (list.Due, Assert.Single(list.Customers).Due));
        Assert.Equal(("CustomersOwe", 160_000m), Assert.Single((await _shop.GetAsync<MoneyResponse>("/api/money")).Debts) is var debt ? (debt.Kind, debt.Amount) : default);

        // 100,000 at once: 30,000 by bank transfer, the rest in cash.
        var id = Guid.NewGuid();
        Task<Reply> PayPartAsync(decimal amount) => _shop.PostAsync($"/api/customers/{_lan}/pay", new { id, locationId = _shop.LocationId, amount, transfer = new { amount = 30_000, reference = "POSABC" } });
        await OkAsync(PayPartAsync(100_000));
        await OkAsync(PayPartAsync(100_000));
        Assert.Equal("request_id_reused", (await PayPartAsync(90_000)).ErrorCode);
        var (a, b) = (await _shop.GetOrderAsync(first), await _shop.GetOrderAsync(second));
        Assert.Equal(("Completed", 0m, 60_000m), (a.Status, a.Due, b.Due));
        Assert.Equal((30_000m, 70_000m), (a.Payments.Concat(b.Payments).Where(p => p.Method == "BankTransfer").Sum(p => p.Amount), a.Payments.Concat(b.Payments).Where(p => p.Method == "Cash").Sum(p => p.Amount)));
        Assert.Contains("only owes 60000", (await PayAsync(60_001)).Body);
        Assert.Equal(HttpStatusCode.BadRequest, (await PayAsync(0)).Status);

        // The sale counts on the day of the goods, and the money when it arrives.
        var books = await _shop.GetAsync<BooksResponse>("/api/books?pack=international");
        Assert.Equal(160_000, books.Figures.Single(f => f.Title == "Revenue without tax").Amount);
        Assert.Equal((1_070_000m, 30_000m), (books.Sheets.Single(s => s.Title == "Cash book").Totals[^1].Number, books.Sheets.Single(s => s.Title == "Bank book").Totals[^1].Number));
        Assert.Equal(1_070_000, (await _shop.GetShiftAsync()).Cash.Expected);
        Assert.Equal(100_000, Assert.Single((await HistoryAsync()).Payments).Amount);

        // Somebody who still owes money for goods cannot turn them into others.
        var exchange = await _shop.PostAsync("/api/exchanges", new
        {
            id = Guid.NewGuid(), orderId = second, returnedLines = new[] { new { orderLineId = b.Lines[0].Id, quantity = 1, condition = "Resellable" } }, lines = new[] { new { variantId = book, quantity = 1 } }, expectedDifference = 0,
        });
        Assert.Equal("order_unpaid", exchange.ErrorCode);
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task Two_sales_at_the_same_moment_cannot_both_use_the_rest_of_the_limit()
    {
        var (book, tea) = (await _shop.AddBookAsync(stock: 9), await _shop.AddBookAsync(stock: 9));
        var replies = await _shop.Database.OverlapAsync($"SELECT 1 FROM customers WHERE id = '{_lan}' FOR UPDATE",
            () => SellAsync(book, 2, 160_000, later: 160_000), () => SellAsync(tea, 2, 160_000, later: 160_000));
        Assert.Single(replies, r => r.Status == HttpStatusCode.Created);
        Assert.Contains("only owe 40000 more", Assert.Single(replies, r => r.Status == HttpStatusCode.Conflict).Body);
        Assert.Equal(160_000, (await HistoryAsync()).Customer.Due);

        // Two payments at the same moment pay once each, and never more than the debt.
        var paid = await _shop.Database.OverlapAsync($"SELECT 1 FROM customers WHERE id = '{_lan}' FOR UPDATE", () => PayAsync(100_000), () => PayAsync(100_000));
        Assert.Single(paid, r => r.Status == HttpStatusCode.NoContent);
        Assert.Equal(60_000, (await HistoryAsync()).Customer.Due);
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task Everybody_sees_and_does_only_their_part()
    {
        var book = await _shop.AddBookAsync(stock: 9);
        var cashier = (await _shop.AddStaffAsync([Permission.Sell])).Client;
        var trusted = (await _shop.AddStaffAsync([Permission.Sell, Permission.SellOnCredit])).Client;
        var elsewhere = (await _shop.AddStaffAsync([Permission.ManageCustomers, Permission.ViewContacts], locationId: await _shop.AddLocationAsync())).Client;

        Assert.Equal("••••••678", Assert.Single(await FindAsync(cashier, "Lan")).Phone);
        Assert.Equal(HttpStatusCode.Forbidden, (await cashier.SendAsync(HttpMethod.Get, "/api/customers")).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await cashier.SendAsync(HttpMethod.Get, $"/api/customers/{_lan}")).Status);
        var hoa = Guid.NewGuid();
        await OkAsync(SaveAsync(cashier, hoa, "Hoa", "0987654321"));
        await OkAsync(SaveAsync(cashier, hoa, "Hoa", "0987654321"));
        Assert.Equal(HttpStatusCode.Forbidden, (await SaveAsync(cashier, hoa, "Hoa", "0987654321", limit: 1_000_000)).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await SaveAsync(cashier, Guid.NewGuid(), "Mai", "0987654322", limit: 1)).Status);
        Assert.Contains("already", (await SaveAsync(cashier, Guid.NewGuid(), "Mai", "+84 987 654 321")).Body);
        Assert.Equal(HttpStatusCode.BadRequest, (await SaveAsync(cashier, Guid.NewGuid(), "Mai", "12")).Status);

        await OkAsync(SellAsync(book, 1, 80_000, client: cashier));
        Assert.Equal(HttpStatusCode.Forbidden, (await SellAsync(book, 1, 80_000, later: 1, client: cashier)).Status);
        Assert.Equal("credit_limit", (await SellAsync(book, 1, 80_000, later: 1, client: trusted, customer: hoa)).ErrorCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SellAsync(book, 1, 80_000, later: 80_001, client: trusted)).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await SellAsync(book, 1, 80_000, later: 1, client: trusted, customer: Guid.Empty)).Status);
        await OkAsync(SellAsync(book, 1, 80_000, later: 80_000, client: trusted));

        // Orders of other locations stay there, but the debt is one.
        var seen = (await elsewhere.SendAsync(HttpMethod.Get, $"/api/customers/{_lan}")).Read<CustomerHistory>();
        Assert.Equal((0, 80_000m, "+84 912 345 678"), (seen.OrderCount, seen.Customer.Due, seen.Customer.Phone));
        await elsewhere.ConfirmAsync("my-own-password");
        Assert.Equal(HttpStatusCode.Forbidden, (await elsewhere.SendAsync(HttpMethod.Post, $"/api/customers/{_lan}/remove", new { })).Status);
        Assert.Equal(1, await _shop.CountAsync("audit_entries", "action = 'customer.limit'"));
        await _shop.CheckBooksAsync();
    }

    [Theory]
    [InlineData("+84 912 345 678")]
    [InlineData("0912345678")]
    [InlineData("0912.345.678")]
    public async Task A_number_is_found_however_it_was_saved_and_is_typed(string saved)
    {
        await OkAsync(SaveAsync(_shop.Owner, _lan, "Lan Nguyen", saved));
        await OkAsync(SaveAsync(_shop.Owner, Guid.NewGuid(), "Bill", "+1 212 555 0123"));
        foreach (var typed in new[] { "0912", "0912 345", "0912 345 67", "0912345678", "+84 912", "+84 912 345 67", "+84912345678", "0084 912", "912 345", "345 678", "678" })
        {
            Assert.True(await FindAsync(_shop.Owner, typed) is [{ Name: "Lan Nguyen" }], typed);
        }

        Assert.Equal("Bill", Assert.Single(await FindAsync(_shop.Owner, "212 555")).Name);
        Assert.Empty(await FindAsync(_shop.Owner, "0913"));

        // Whoever sees only the end cannot work out the rest, digit by digit.
        var cashier = (await _shop.AddStaffAsync([Permission.Sell])).Client;
        foreach (var typed in new[] { "0912 345 678", "+84 912 345 678", "678", "lan" })
        {
            Assert.True(await FindAsync(cashier, typed) is [{ Phone: "••••••678" }], typed);
        }

        foreach (var typed in new[] { "5678", "0912", "912", "12345678", "+84 912" })
        {
            Assert.True(await FindAsync(cashier, typed) is [], typed);
        }

        var lead = (await _shop.AddStaffAsync([Permission.ManageCustomers])).Client;
        Assert.Empty((await lead.SendAsync(HttpMethod.Get, "/api/customers?text=5678")).Read<CustomersResponse>().Customers);
    }

    [Fact]
    public async Task Paying_a_debt_and_returning_goods_at_the_same_moment_do_not_block_each_other()
    {
        var (book, tea) = (await _shop.AddBookAsync(stock: 9), await _shop.AddBookAsync(stock: 9));
        var second = Guid.NewGuid();
        await OkAsync(SellAsync(book, 1, 80_000, later: 80_000));
        _shop.Factory.Clock.Skip(TimeSpan.FromMinutes(1));
        await OkAsync(SellAsync(tea, 2, 160_000, later: 20_000, id: second));
        var order = await _shop.GetOrderAsync(second);

        // The return has the second order and waits for the goods, while the payment begins with the first order.
        var replies = await _shop.Database.OverlapInOrderAsync($"SELECT 1 FROM variants WHERE id = '{tea}' FOR UPDATE", () => _shop.ReturnPartAsync(order, 1), () => PayAsync(90_000));
        Assert.True(replies[0].Status == HttpStatusCode.Created, replies[0].Body);
        // The goods that came back paid for the rest of the second order.
        Assert.Contains("only owes 80000", replies[1].Body);
        await OkAsync(PayAsync(80_000));
        Assert.Equal((0m, 1_160_000m), ((await HistoryAsync()).Customer.Due, (await _shop.GetShiftAsync()).Cash.Expected));
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task A_return_never_pays_out_money_that_nobody_saw()
    {
        var book = await _shop.AddBookAsync(stock: 9);
        var id = Guid.NewGuid();
        await OkAsync(SellAsync(book, 1, 80_000, later: 80_000, id: id));
        var line = new { orderLineId = (await _shop.GetOrderAsync(id)).Lines[0].Id, quantity = 1, condition = "Resellable" };
        // The page says that no money moves, and then the customer pays at another till.
        await OkAsync(PayAsync(80_000));
        Task<Reply> ReturnAsync(decimal expectedRefund, bool refundLater = false) => _shop.PostAsync("/api/returns", new { id = Guid.NewGuid(), orderId = id, lines = new[] { line }, expectedRefund, refundLater });
        Assert.Equal("refund_changed", (await ReturnAsync(0)).ErrorCode);
        Assert.Equal("refund_changed", (await ReturnAsync(0, refundLater: true)).ErrorCode);
        Assert.Empty((await _shop.GetOrderAsync(id)).Returns);
        Assert.Equal(1_080_000, (await _shop.GetShiftAsync()).Cash.Expected);
        await OkAsync(ReturnAsync(80_000));
        Assert.Equal(1_000_000, (await _shop.GetShiftAsync()).Cash.Expected);
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task A_debt_does_not_keep_a_location_open()
    {
        var (second, book) = (await _shop.AddLocationAsync(), await _shop.AddBookAsync());
        await _shop.ReceiveAsync(book, 1, 50_000, locationId: second);
        await OkAsync(_shop.PostAsync("/api/counter-sales", new
        {
            id = Guid.NewGuid(), locationId = second, expectedTotal = 80_000, lines = new[] { new { variantId = book, quantity = 1 } }, customerId = _lan, paidLater = 80_000,
        }));
        await OkAsync(_shop.PostAsync($"/api/locations/{second}/close", new { }));
        // Another location takes the money.
        await OkAsync(PayAsync(80_000));
        Assert.Equal(0, (await HistoryAsync()).Customer.Due);
        await _shop.CheckBooksAsync();
    }

    private Task<Reply> SellAsync(Guid variantId, decimal quantity, decimal total, decimal? later = null, Guid? id = null, HttpClient? client = null, Guid? customer = null) => (client ?? _shop.Owner).SendAsync(HttpMethod.Post, "/api/counter-sales", new
    {
        id = id ?? Guid.NewGuid(), locationId = _shop.LocationId, expectedTotal = total, lines = new[] { new { variantId, quantity } }, customerId = customer == Guid.Empty ? (Guid?)null : customer ?? _lan, paidLater = later,
    });

    private Task<Reply> PayAsync(decimal amount) => _shop.PostAsync($"/api/customers/{_lan}/pay", new { id = Guid.NewGuid(), locationId = _shop.LocationId, amount });

    private Task<Reply> RemoveAsync() => _shop.PostAsync($"/api/customers/{_lan}/remove", new { });

    private static Task<Reply> SaveAsync(HttpClient client, Guid id, string name, string phone, decimal? limit = null) =>
        client.SendAsync(HttpMethod.Put, $"/api/customers/{id}", new { name, phone, creditLimit = limit });

    private Task<CustomerHistory> HistoryAsync() => _shop.GetAsync<CustomerHistory>($"/api/customers/{_lan}");

    private static async Task<List<CustomerMatch>> FindAsync(HttpClient client, string text) =>
        (await client.SendAsync(HttpMethod.Get, $"/api/customers/find?text={Uri.EscapeDataString(text)}")).Read<List<CustomerMatch>>();

    private static async Task OkAsync(Task<Reply> request)
    {
        var reply = await request;
        Assert.True(reply.Status is HttpStatusCode.NoContent or HttpStatusCode.Created or HttpStatusCode.OK, reply.Body);
    }
}
