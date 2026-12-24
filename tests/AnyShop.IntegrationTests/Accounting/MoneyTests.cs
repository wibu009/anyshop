using System.Net;
using AnyShop.Common.Application.Access;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Accounting.Application.Books;
using AnyShop.Modules.Accounting.Application.Expenses;
using AnyShop.Modules.Accounting.Application.Money;
using AnyShop.Modules.Accounting.Contracts;
using AnyShop.Modules.Inventory.Application.Reports.GetStockReport;
using AnyShop.Modules.Inventory.Application.Suppliers;
using AnyShop.Modules.Inventory.Application.Suppliers.SupplierAccounts;

namespace AnyShop.IntegrationTests.Accounting;

/// <summary>The milestone 22 acceptance check: the bank book says the same as the statement of the bank, and nothing counts twice.</summary>
public sealed class MoneyTests : IAsyncLifetime
{
    /// <summary>The page sends no day for cash.</summary>
    private static readonly DateOnly? Dayless = DateOnly.MinValue;
    private Shop _shop = null!;
    private Guid _supplier;

    public async ValueTask InitializeAsync()
    {
        _shop = await Shop.StartAsync();
        _supplier = (await _shop.PostAsync("/api/suppliers", new { name = "Penguin" })).Read<SupplierResponse>().Id;
    }

    public ValueTask DisposeAsync() => _shop.DisposeAsync();

    [Fact]
    public async Task After_a_month_the_books_of_the_bank_and_the_drawer_are_right()
    {
        var book = await _shop.AddBookAsync();
        await OkAsync(MoveAsync("MoneyIn", 10_000_000, text: "What was there before AnyShop"));
        await OkAsync(ReceiveAsync(book, 10, 40_000, "Later"));
        await OkAsync(ReceiveAsync(book, 2, 30_000, "Drawer", drawer: _shop.ShiftId));
        await OkAsync(ReceiveAsync(book, 1, 45_000, "Bank"));
        await OkAsync(ReceiveAsync(book, 1, 45_000, "Owner"));
        await _shop.SellOkAsync(book, 3, 240_000);
        await OkAsync(MoveAsync("SupplierPayment", 250_000, paidFrom: "Bank", supplier: _supplier, document: "TT-1"));
        await OkAsync(MoveAsync("CashToBank", 500_000, drawer: _shop.ShiftId));
        await OkAsync(MoveAsync("BankToCash", 20_000, drawer: _shop.ShiftId));
        await OkAsync(MoveAsync("GatewayPayout", 100_000, fee: 2_200));
        await OkAsync(MoveAsync("MoneyOut", 1_000_000, text: "For the owner"));
        await OkAsync(SpendAsync(30_000, "Drawer", drawer: _shop.ShiftId));

        // 10,000,000 − 45,000 − 250,000 + 500,000 − 20,000 + 97,800 − 1,000,000
        const decimal Bank = 9_282_800;
        // 1,000,000 − 60,000 + 240,000 − 500,000 + 20,000 − 30,000
        const decimal Cash = 670_000;
        var money = await MoneyAsync();
        Assert.Equal((Bank, Cash, -100_000m), (Balance(money, "Bank"), Balance(money, "Cash"), Balance(money, "Gateway")));
        Assert.Equal(Cash, (await _shop.GetShiftAsync()).Cash.Expected);
        var books = await BooksAsync();
        Assert.Equal((Bank, Cash), (Sheet(books, "Bank book").Totals[^1].Number, Sheet(books, "Cash book").Totals[^1].Number));

        // Neither the goods nor the money that only moved are a cost. The fee and the expense are.
        Assert.Equal(32_200, Figure(books, "Expenses without tax"));
        Assert.Equal((await _shop.GetAsync<StockReport>("/api/reports/stock")).Value, Sheet(books, "Stock by product").Totals[^1].Number);
        Assert.Equal(550_000, Sheet(books, "Purchases of goods").Totals[^1].Number);
        var debt = Assert.Single(await DebtsAsync());
        Assert.Equal((550_000m, 400_000m, 150_000m), (debt.Bought, debt.Paid, debt.Owed));
        var account = await AccountAsync();
        Assert.Equal((150_000m, 150_000m, 8), (account.Owed, account.Entries[0].Balance, account.Entries.Count));
        Assert.Equal(0, account.Entries.Where(e => e.Kind == "Payment").Sum(e => e.Change) + debt.Paid);
        Assert.Equal(1, await _shop.CountAsync("expenses"));

        // An accountant in Vietnam does not have to read English.
        var texts = (await _shop.GetAsync<BooksResponse>("/api/books?pack=vn-household-income")).Sheets.SelectMany(s => s.Rows).SelectMany(r => r.Cells).Select(c => c.Text).OfType<string>().ToHashSet();
        Assert.Superset(new HashSet<string> { "Nộp tiền mặt vào ngân hàng", "Trả tiền nhà cung cấp: Penguin", "Cổng thanh toán chuyển tiền", "Rút tiền ra: For the owner" }, texts);
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task An_entry_counts_once_and_is_reversed_and_never_changed()
    {
        var id = Guid.NewGuid();
        Task<Reply> TakeAsync(decimal amount) => MoveAsync("CashToBank", amount, drawer: _shop.ShiftId, id: id);
        await OkAsync(TakeAsync(300_000));
        await OkAsync(TakeAsync(300_000));
        Assert.Equal("request_id_reused", (await TakeAsync(400_000)).ErrorCode);
        Assert.Equal(700_000, (await _shop.GetShiftAsync()).Cash.Expected);

        Assert.Equal(HttpStatusCode.BadRequest, (await ReverseAsync(id, drawer: null)).Status);
        var back = Guid.NewGuid();
        await OkAsync(ReverseAsync(id, _shop.ShiftId, back));
        await OkAsync(ReverseAsync(id, _shop.ShiftId, back));
        Assert.Equal("already_reversed", (await ReverseAsync(id, _shop.ShiftId)).ErrorCode);
        Assert.Equal("is_reversal", (await ReverseAsync(back, _shop.ShiftId)).ErrorCode);
        Assert.Equal(1_000_000, (await _shop.GetShiftAsync()).Cash.Expected);
        var money = await MoneyAsync();
        Assert.Equal((0m, 1_000_000m), (Balance(money, "Bank"), Balance(money, "Cash")));
        Assert.Equal([(-300_000m, false), (300_000m, true)], money.Moves.Select(m => (m.Amount, m.IsReversed)));
        await Assert.ThrowsAnyAsync<Exception>(() => _shop.Database.ExecuteAsync("UPDATE money_moves SET amount = 1"));

        // The same for an expense from a drawer.
        var expense = Guid.NewGuid();
        await OkAsync(SpendAsync(40_000, "Drawer", _shop.ShiftId, expense));
        Assert.Equal(960_000, (await _shop.GetShiftAsync()).Cash.Expected);
        Assert.Equal(HttpStatusCode.BadRequest, (await _shop.PostAsync($"/api/expenses/{expense}/reverse", new { id = Guid.NewGuid(), reason = "Twice" })).Status);
        await OkAsync(_shop.PostAsync($"/api/expenses/{expense}/reverse", new { id = Guid.NewGuid(), reason = "Twice", cashShiftId = _shop.ShiftId }));
        Assert.Equal(1_000_000, (await _shop.GetShiftAsync()).Cash.Expected);
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task Entries_that_cannot_be_true_are_refused()
    {
        var today = Today();
        Assert.Equal("not_enough_cash", (await MoveAsync("CashToBank", 1_000_001, drawer: _shop.ShiftId)).ErrorCode);
        foreach (var refused in new[]
        {
            MoveAsync("CashToBank", 1), MoveAsync("CashToBank", 0, drawer: _shop.ShiftId), MoveAsync("CashToBank", 1, drawer: _shop.ShiftId, day: today.AddDays(-1)),
            MoveAsync("MoneyIn", 1, text: "x", day: today.AddDays(1)), MoveAsync("MoneyIn", 1), MoveAsync("GatewayPayout", 100, fee: 101), MoveAsync("SupplierPayment", 1, paidFrom: "Bank"),
            MoveAsync("SupplierPayment", 1, paidFrom: "Bank", supplier: Guid.NewGuid()), MoveAsync("SupplierPayment", 1, supplier: _supplier), MoveAsync("SupplierPayment", 1, paidFrom: "Drawer", supplier: _supplier),
            MoveAsync("Stolen", 1), ReceiveAsync(await _shop.AddBookAsync(), 1, 1, "Later", noSupplier: true), ReceiveAsync(await _shop.AddBookAsync(), 1, 1, "Bank", noSupplier: true), ReceiveAsync(await _shop.AddBookAsync(), 1, 1, "Drawer"),
        })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await refused).Status);
        }

        // Goods whose payment fails do not arrive.
        var book = await _shop.AddBookAsync();
        Assert.Equal("not_enough_cash", (await ReceiveAsync(book, 100, 50_000, "Drawer", _shop.ShiftId)).ErrorCode);
        Assert.Equal((0m, 0L), (await _shop.OnHandAsync(book), await _shop.CountAsync("goods_receipts")));

        await _shop.PostAsync($"/api/cash-shifts/{_shop.ShiftId}/close", new { countedCash = 1_000_000 });
        Assert.Equal(HttpStatusCode.Conflict, (await MoveAsync("CashToBank", 1, drawer: _shop.ShiftId)).Status);
        Assert.Empty(await _shop.GetAsync<List<OpenDrawer>>("/api/money/drawers"));

        // Closed books stay closed for these entries, too. A reversal then belongs to today.
        var id = Guid.NewGuid();
        await OkAsync(MoveAsync("MoneyIn", 5_000, text: "Loan", id: id));
        _shop.Factory.Clock.Skip(TimeSpan.FromDays(2));
        await _shop.Owner.SignInAsync(ShopFactory.OwnerEmail, ShopFactory.OwnerPassword);
        await OkAsync(_shop.PostAsync("/api/books/periods", new { id = Guid.NewGuid(), from = today, to = today }));
        Assert.Equal("period_closed", (await MoveAsync("MoneyIn", 1, text: "Late", day: today)).ErrorCode);
        await OkAsync(ReverseAsync(id, drawer: null));
        Assert.Equal(Today(), (await MoneyAsync()).Moves[0].Day);
        Assert.Empty((await BooksAsync(today, today)).Closed.Single().Changes);
    }

    /// <summary>The browser repeats a request whose answer got lost, and that can be on the next day.</summary>
    [Fact]
    public async Task Cash_that_moved_before_midnight_does_not_move_again_after_it()
    {
        var (toBank, toSupplier) = (Guid.NewGuid(), Guid.NewGuid());
        Task<Reply> CashAsync() => MoveAsync("CashToBank", 300_000, drawer: _shop.ShiftId, id: toBank, day: Dayless);
        Task<Reply> PayAsync() => MoveAsync("SupplierPayment", 100_000, paidFrom: "Drawer", supplier: _supplier, drawer: _shop.ShiftId, id: toSupplier, day: Dayless);
        await OkAsync(CashAsync());
        await OkAsync(PayAsync());
        _shop.Factory.Clock.Skip(TimeSpan.FromHours(24));
        await _shop.Owner.SignInAsync(ShopFactory.OwnerEmail, ShopFactory.OwnerPassword);
        await OkAsync(CashAsync());
        await OkAsync(PayAsync());
        var money = await MoneyAsync();
        Assert.Equal((300_000m, 600_000m), (Balance(money, "Bank"), Balance(money, "Cash")));
        Assert.Equal(2, await _shop.CountAsync("money_moves"));
    }

    [Fact]
    public async Task Cash_stays_with_the_people_of_its_location_and_leaves_a_trace()
    {
        var (elsewhere, payment) = (await _shop.AddLocationAsync(), Guid.NewGuid());
        await OkAsync(MoveAsync("SupplierPayment", 200_000, paidFrom: "Drawer", supplier: _supplier, drawer: _shop.ShiftId, id: payment));
        Assert.Equal(1, await _shop.CountAsync("audit_entries", "action = 'cash.removed'"));
        var stranger = (await _shop.AddStaffAsync([Permission.PaySuppliers, Permission.ManageCash], locationId: elsewhere)).Client;
        var far = Guid.NewGuid();
        await OkAsync(stranger.SendAsync(HttpMethod.Post, "/api/cash-shifts", new { id = far, locationId = elsewhere, register = "Far", openingFloat = 0 }));
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.SendAsync(HttpMethod.Post, $"/api/money/moves/{payment}/reverse", new { id = Guid.NewGuid(), reason = "Mine now", cashShiftId = far })).Status);

        // The books are for the whole shop, whatever somebody may do at one location.
        var keeper = (await _shop.AddStaffAsync([Permission.KeepBooks])).Client;
        Assert.Equal(HttpStatusCode.Forbidden, (await keeper.SendAsync(HttpMethod.Get, "/api/suppliers/debts")).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await keeper.SendAsync(HttpMethod.Get, $"/api/suppliers/{_supplier}/account")).Status);

        // An emoji where the words are cut.
        await OkAsync(MoveAsync("CashToBank", 1_000, drawer: _shop.ShiftId, text: new string('x', 175) + "😀" + new string('y', 20)));
        await _shop.CheckBooksAsync();
    }

    /// <summary>A form that adds goods and expenses must not count the price difference, because it is in the goods already.</summary>
    [Theory]
    [InlineData("gb-vat", "Box 7: total purchases without VAT")]
    [InlineData("sg-gst", "Box 5: taxable purchases")]
    public async Task Purchases_count_what_the_supplier_gave_for_goods_that_went_back(string pack, string box)
    {
        var book = await _shop.AddBookAsync();
        await OkAsync(ReceiveAsync(book, 10, 40_000, "Later"));
        await OkAsync(SpendAsync(30_000, "Bank"));
        await OkAsync(_shop.PostAsync("/api/supplier-returns", new { id = Guid.NewGuid(), supplierId = _supplier, locationId = _shop.LocationId, lines = new[] { new { variantId = book, quantity = 4 } }, credit = 100_000 }));
        Assert.Equal(330_000, Figure(await _shop.GetAsync<BooksResponse>($"/api/books?pack={pack}"), box));
    }

    [Fact]
    public async Task Two_people_cannot_take_the_same_cash()
    {
        var replies = await _shop.Database.OverlapAsync($"SELECT 1 FROM cash_shifts WHERE id = '{_shop.ShiftId}' FOR UPDATE",
            () => MoveAsync("CashToBank", 700_000, drawer: _shop.ShiftId),
            () => _shop.PostAsync("/api/cash-movements", new { id = Guid.NewGuid(), cashShiftId = _shop.ShiftId, kind = "Removed", amount = 700_000, reason = "Safe" }));
        Assert.Single(replies, r => r.Body.Contains("not_enough_cash", StringComparison.Ordinal));
        Assert.Equal(300_000, (await _shop.GetShiftAsync()).Cash.Expected);
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task Goods_go_back_to_the_supplier_and_the_shop_owes_less()
    {
        var (book, phone) = (await _shop.AddBookAsync(), await _shop.AddPhoneAsync());
        await OkAsync(ReceiveAsync(book, 10, 40_000, "Later"));
        await OkAsync(_shop.PostAsync("/api/goods-receipts", new
        {
            id = Guid.NewGuid(), locationId = _shop.LocationId, supplierId = _supplier, paidFrom = "Later", lines = new[] { new { variantId = phone, unitCost = 3_000_000, serials = new[] { "SN-1", "SN-2" } } },
        }));
        var id = Guid.NewGuid();
        object lines = new object[] { new { variantId = book, quantity = 4 }, new { variantId = phone, serial = "sn-1" } };
        // The supplier only gives 3,100,000 for goods that cost 3,160,000.
        Task<Reply> SendAsync(decimal credit) => _shop.PostAsync("/api/supplier-returns", new { id, supplierId = _supplier, locationId = _shop.LocationId, lines, credit, note = "Broken covers" });
        await OkAsync(SendAsync(3_100_000));
        await OkAsync(SendAsync(3_100_000));
        Assert.Equal("request_id_reused", (await SendAsync(1)).ErrorCode);

        Assert.Equal((6m, 1m), (await _shop.OnHandAsync(book), await _shop.OnHandAsync(phone)));
        Assert.Equal(6_400_000 - 3_100_000, Assert.Single(await DebtsAsync()).Owed);
        Assert.Equal(("Return", -3_100_000m, "Broken covers"), (await AccountAsync()).Entries[0] is var e ? (e.Kind, e.Change, e.Text) : default);
        var books = await BooksAsync();
        Assert.Equal((3_300_000m, 60_000m, 0m), (Sheet(books, "Purchases of goods").Totals[^1].Number, Figure(books, "Expenses without tax"), Figure(books, "Broken, lost and missing goods")));
        Assert.Equal((await _shop.GetAsync<StockReport>("/api/reports/stock")).Value, Sheet(books, "Stock by product").Totals[^1].Number);

        // The piece is gone, until the supplier sends it again.
        Assert.NotEqual(HttpStatusCode.Created, (await _shop.SellSerialAsync(phone, "SN-1", 5_000_000)).Status);
        Assert.Equal(HttpStatusCode.Created, (await _shop.ReceiveSerialsAsync(phone, 2_900_000, "SN-1")).Status);
        Assert.Equal(HttpStatusCode.Created, (await _shop.SellSerialAsync(phone, "SN-1", 5_000_000)).Status);

        foreach (var wrong in new object[]
        {
            new object[] { new { variantId = book, quantity = 7 } }, new object[] { new { variantId = book, serial = "X" } }, new object[] { new { variantId = phone, quantity = 1 } },
            new object[] { new { variantId = phone, serial = "SN-1" } }, Array.Empty<object>(),
        })
        {
            var reply = await _shop.PostAsync("/api/supplier-returns", new { id = Guid.NewGuid(), supplierId = _supplier, locationId = _shop.LocationId, lines = wrong });
            Assert.Contains(reply.Status, new[] { HttpStatusCode.BadRequest, HttpStatusCode.Conflict, HttpStatusCode.NotFound });
        }

        // The supplier owes the shop now, and pays it back into the drawer.
        await OkAsync(MoveAsync("SupplierPayment", 4_000_000, paidFrom: "Owner", supplier: _supplier));
        Assert.Equal(-700_000, Assert.Single(await DebtsAsync()).Owed);
        await OkAsync(MoveAsync("SupplierRefund", 700_000, paidFrom: "Drawer", supplier: _supplier, drawer: _shop.ShiftId));
        Assert.Equal((0m, 6_700_000m), (Assert.Single(await DebtsAsync()).Owed, (await _shop.GetShiftAsync()).Cash.Expected));
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task Everybody_does_only_their_part()
    {
        var book = await _shop.AddBookAsync();
        var receiver = (await _shop.AddStaffAsync([Permission.ReceiveGoods])).Client;
        var payer = (await _shop.AddStaffAsync([Permission.PaySuppliers])).Client;
        var elsewhere = (await _shop.AddStaffAsync([Permission.PaySuppliers], locationId: await _shop.AddLocationAsync())).Client;
        Task<Reply> ReceiveAsAsync(string? paidFrom) => receiver.SendAsync(HttpMethod.Post, "/api/goods-receipts", Receipt(book, 1, 50_000, paidFrom, null, Guid.NewGuid()));
        Assert.Equal(HttpStatusCode.Forbidden, (await ReceiveAsAsync("Bank")).Status);
        Assert.Equal(HttpStatusCode.Created, (await ReceiveAsAsync("Later")).Status);
        // Nobody said how it was paid, so it is no debt.
        Assert.Equal(HttpStatusCode.Created, (await ReceiveAsAsync(null)).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await receiver.SendAsync(HttpMethod.Get, "/api/suppliers/debts")).Status);

        Assert.Equal(50_000, Assert.Single((await payer.SendAsync(HttpMethod.Get, "/api/suppliers/debts")).Read<List<SupplierDebt>>()).Owed);
        object Pay(string kind) => new { id = Guid.NewGuid(), day = Today(), kind, amount = 50_000, paidFrom = "Drawer", supplierId = _supplier, cashShiftId = _shop.ShiftId };
        Assert.Equal(HttpStatusCode.Forbidden, (await payer.SendAsync(HttpMethod.Post, "/api/money/moves", Pay("CashToBank"))).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await elsewhere.SendAsync(HttpMethod.Post, "/api/money/moves", Pay("SupplierPayment"))).Status);
        Assert.Empty((await elsewhere.SendAsync(HttpMethod.Get, "/api/money/drawers")).Read<List<OpenDrawer>>());
        await OkAsync(payer.SendAsync(HttpMethod.Post, "/api/money/moves", Pay("SupplierPayment")));
        Assert.Equal(HttpStatusCode.Forbidden, (await payer.SendAsync(HttpMethod.Get, "/api/money")).Status);
        Assert.Equal(0, Assert.Single(await DebtsAsync()).Owed);
    }

    private static object Receipt(Guid variantId, decimal quantity, decimal unitCost, string? paidFrom, Guid? drawer, Guid? supplierId, Guid? id = null, Guid locationId = default) =>
        new { id = id ?? Guid.NewGuid(), locationId, supplierId, paidFrom, cashShiftId = drawer, lines = new[] { new { variantId, quantity, unitCost } } };

    private object Receipt(Guid variantId, decimal quantity, decimal unitCost, string? paidFrom, Guid? drawer, Guid id) => Receipt(variantId, quantity, unitCost, paidFrom, drawer, _supplier, id, _shop.LocationId);

    private Task<Reply> ReceiveAsync(Guid variantId, decimal quantity, decimal unitCost, string paidFrom, Guid? drawer = null, bool noSupplier = false) =>
        _shop.PostAsync("/api/goods-receipts", Receipt(variantId, quantity, unitCost, paidFrom, drawer, noSupplier ? null : _supplier, Guid.NewGuid(), _shop.LocationId));

    private Task<Reply> MoveAsync(
        string kind, decimal amount, decimal? fee = null, string? paidFrom = null, Guid? supplier = null, Guid? drawer = null, string? text = null, string? document = null, DateOnly? day = null, Guid? id = null) =>
        _shop.PostAsync("/api/money/moves", new { id = id ?? Guid.NewGuid(), day = day == Dayless ? (DateOnly?)null : day ?? Today(), kind, amount, fee, paidFrom, supplierId = supplier, cashShiftId = drawer, text, document });

    private Task<Reply> ReverseAsync(Guid moveId, Guid? drawer, Guid? id = null) => _shop.PostAsync($"/api/money/moves/{moveId}/reverse", new { id = id ?? Guid.NewGuid(), reason = "A mistake", cashShiftId = drawer });

    private Task<Reply> SpendAsync(decimal total, string paidFrom, Guid? drawer = null, Guid? id = null) =>
        _shop.PostAsync("/api/expenses", new { id = id ?? Guid.NewGuid(), day = Today(), kind = "Supplies", text = "Bags", total, paidFrom, cashShiftId = drawer });

    private static async Task OkAsync(Task<Reply> request)
    {
        var reply = await request;
        Assert.True(reply.Status is HttpStatusCode.NoContent or HttpStatusCode.Created, reply.Body);
    }

    private Task<MoneyResponse> MoneyAsync() => _shop.GetAsync<MoneyResponse>("/api/money");

    private static decimal Balance(MoneyResponse money, string account) => money.Balances.SingleOrDefault(b => b.Account == account)?.Amount ?? 0;

    private Task<List<SupplierDebt>> DebtsAsync() => _shop.GetAsync<List<SupplierDebt>>("/api/suppliers/debts");

    private Task<SupplierAccountResponse> AccountAsync() => _shop.GetAsync<SupplierAccountResponse>($"/api/suppliers/{_supplier}/account");

    private Task<BooksResponse> BooksAsync(DateOnly? from = null, DateOnly? to = null) =>
        _shop.GetAsync<BooksResponse>($"/api/books?pack=international{(from is null ? "" : $"&from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}")}");

    private static SheetResponse Sheet(BooksResponse books, string title) => books.Sheets.Single(s => s.Title == title);

    private static decimal Figure(BooksResponse books, string title) => books.Figures.Single(f => f.Title == title).Amount;

    private DateOnly Today() => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_shop.Factory.Clock.GetUtcNow(), TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh")).DateTime);
}
