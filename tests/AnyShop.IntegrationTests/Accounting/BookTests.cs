using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Xml.Linq;
using AnyShop.Common.Application.Access;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Accounting.Application.Books;
using AnyShop.Modules.Accounting.Application.Expenses;
using AnyShop.Modules.Configuration.Application.Drafts.GetDraft;
using AnyShop.Modules.Inventory.Application.Reports.GetStockReport;
using AnyShop.Modules.Orders.Application.Orders.GetOrder;
using AnyShop.Modules.Orders.Application.Reports.GetSalesReport;

namespace AnyShop.IntegrationTests.Accounting;

/// <summary>The milestone 16 acceptance check: the books say the same as the ledgers, in the form of every country.</summary>
public sealed class BookTests : IAsyncLifetime
{
    private Shop _shop = null!;

    public async ValueTask InitializeAsync() => _shop = await Shop.StartAsync();

    public ValueTask DisposeAsync() => _shop.DisposeAsync();

    [Fact]
    public async Task The_books_add_up_to_the_reports_and_to_the_drawer()
    {
        await SellAllKindsAsync();
        await SpendAsync(110_000, "Rent", paidFrom: "Bank", taxRate: 10);
        await SpendAsync(20_000, "Supplies", paidFrom: "Drawer");

        var books = await BooksAsync("international");
        var (sales, stock) = (await _shop.GetAsync<SalesReport>("/api/reports/sales"), await _shop.GetAsync<StockReport>("/api/reports/stock"));
        Assert.Equal(sales.Total.Net + sales.Total.DeliveryFees, Figure(books, "Revenue without tax"));
        Assert.Equal(sales.Total.Tax, Figure(books, "Tax on sales"));
        Assert.Equal(sales.Total.Cost, Figure(books, "Cost of the goods that were sold"));
        Assert.Equal(120_000, Figure(books, "Expenses without tax"));
        Assert.Equal(10_000, Figure(books, "Tax in expenses"));
        Assert.Equal(sales.Total.Profit + sales.Total.DeliveryFees - 120_000 - Figure(books, "Broken, lost and missing goods"), Figure(books, "Profit before income tax"));

        var cash = (await _shop.GetShiftAsync()).Cash;
        Assert.Equal(cash.Expected, Sheet(books, "Cash book").Totals[^1].Number);
        // The bank got nothing yet but paid the rent.
        Assert.Equal(-110_000, Sheet(books, "Bank book").Totals[^1].Number);
        Assert.Equal(stock.Value, Sheet(books, "Stock by product").Totals[^1].Number);
        Assert.Equal(sales.Total.Net + sales.Total.DeliveryFees, Sheet(books, "Sales by tax rate").Totals[1].Number);

        // Every sale leads to its order.
        var rows = Sheet(books, "Sales").Rows;
        Assert.All(rows, r => Assert.NotNull(r.OrderId));
        Assert.Equal((await _shop.GetAsync<OrderResponse>($"/api/orders/{rows[0].OrderId}")).Number, rows[0].Cells[2].Text);
        Assert.Contains("only a suggestion", books.Notice);
    }

    [Fact]
    public async Task Every_country_gets_its_form_with_a_warning_and_a_file_that_opens()
    {
        await SellAllKindsAsync();
        await SpendAsync(110_000, "Rent", taxRate: 10, text: "=1+1 <&> \u0001 rent");
        var packs = (await _shop.GetAsync<BookPacksResponse>("/api/books/packs")).Packs;
        Assert.True(packs.Count >= 10);
        foreach (var pack in packs)
        {
            var books = await BooksAsync(pack.Key);
            Assert.NotEmpty(books.Sheets);
            Assert.True(pack.Country is null || books.LocalNotice is { Length: > 20 }, pack.Key);
            Assert.True(pack.Country is null || pack.Sources.Count > 0, pack.Key);
            // A pack that comes with AnyShop is a good start for one's own.
            var draft = await _shop.PostAsync("/api/configuration/drafts", new { title = "Books", changes = new[] { new { section = "books", key = pack.Key, value = Copy(pack) } } });
            Assert.Empty(draft.Read<DraftResponse>().Problems);

            var (name, sheets) = await FileAsync(pack.Key);
            Assert.EndsWith(".xlsx", name);
            Assert.Equal(books.Sheets.Count + (books.Figures.Count > 0 ? 2 : 1), sheets.Count);
            Assert.All(sheets, s => Assert.Contains("only a suggestion", s));
        }

        Assert.Contains((await FileAsync("international")).Sheets, s => s.Contains("=1+1 <&>  rent"));
        Assert.True(await _shop.CountAsync("audit_entries", "action = 'books.downloaded'") > packs.Count);
    }

    /// <summary>A tax that only counts above an amount in a year counts exactly once, in the period in which it is reached.</summary>
    [Fact]
    public async Task A_figure_can_count_above_an_amount_in_a_year()
    {
        var book = await _shop.AddBookAsync(price: 600_000_000, stock: 10);
        // Far from the end of a year, whenever the test runs.
        var now = _shop.Factory.Clock.GetUtcNow();
        _shop.Factory.Clock.Skip(new DateTimeOffset(now.Year + 1, 3, 10, 5, 0, 0, TimeSpan.Zero) - now);
        await _shop.Owner.SignInAsync(ShopFactory.OwnerEmail, ShopFactory.OwnerPassword);
        await _shop.SellOkAsync(book, 1, 600_000_000);
        _shop.Factory.Clock.Skip(TimeSpan.FromDays(31));
        await _shop.Owner.SignInAsync(ShopFactory.OwnerEmail, ShopFactory.OwnerPassword);
        await _shop.SellOkAsync(book, 2, 1_200_000_000);
        var year = now.Year + 1;
        var first = await BooksAsync("vn-household-revenue", new DateOnly(year, 1, 1), new DateOnly(year, 3, 31));
        var second = await BooksAsync("vn-household-revenue", new DateOnly(year, 4, 1), new DateOnly(year, 4, 30));
        Assert.Equal((0m, 0m), (Figure(first, "Phần doanh thu vượt 1 tỷ đồng tính từ đầu năm"), Figure(first, "Thuế TNCN ước tính, 0,5% phần vượt")));
        Assert.Equal((800_000_000m, 4_000_000m), (Figure(second, "Phần doanh thu vượt 1 tỷ đồng tính từ đầu năm"), Figure(second, "Thuế TNCN ước tính, 0,5% phần vượt")));
        Assert.Equal(12_000_000, Figure(second, "Thuế GTGT ước tính, 1% doanh thu"));
    }

    [Fact]
    public async Task Expenses_are_reversed_and_never_changed()
    {
        var id = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.NoContent, (await SpendAsync(50_000, "Fees", id: id)).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await SpendAsync(50_000, "Fees", id: id)).Status);
        Assert.Equal("request_id_reused", (await SpendAsync(60_000, "Fees", id: id)).ErrorCode);
        Assert.Equal(1, await _shop.CountAsync("expenses"));

        var body = new { id = Guid.NewGuid(), reason = "Typed twice" };
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync($"/api/expenses/{id}/reverse", body)).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync($"/api/expenses/{id}/reverse", body)).Status);
        Assert.Equal("already_reversed", (await _shop.PostAsync($"/api/expenses/{id}/reverse", body with { id = Guid.NewGuid() })).ErrorCode);
        Assert.Equal("is_reversal", (await _shop.PostAsync($"/api/expenses/{body.id}/reverse", body with { id = Guid.NewGuid() })).ErrorCode);
        Assert.Equal(0, Figure(await BooksAsync("international"), "Expenses without tax"));
        Assert.Equal([(-50_000m, false), (50_000m, true)], (await _shop.GetAsync<ExpensesResponse>("/api/expenses")).Expenses.Select(e => (e.Total, e.IsReversed)));
        await Assert.ThrowsAnyAsync<Exception>(() => _shop.Database.ExecuteAsync("UPDATE expenses SET total = 1"));

        Assert.Contains("cannot be in the future", (await SpendAsync(1, "Fees", day: Today().AddDays(1))).Body);
        Assert.Equal(HttpStatusCode.BadRequest, (await SpendAsync(0, "Fees")).Status);
    }

    [Fact]
    public async Task Closed_books_stay_as_they_are_or_say_what_changed()
    {
        var book = await _shop.AddBookAsync(price: 100_000, stock: 10);
        var expense = Guid.NewGuid();
        await SpendAsync(50_000, "Fees", id: expense);
        await _shop.SellOkAsync(book, 1, 100_000);
        var day = Today();
        Task<Reply> CloseAsync(DateOnly from, DateOnly to) => _shop.PostAsync("/api/books/periods", new { id = Guid.NewGuid(), from, to });
        Assert.Contains("not over yet", (await CloseAsync(day, day)).Body);

        _shop.Factory.Clock.Skip(TimeSpan.FromDays(2));
        await _shop.Owner.SignInAsync(ShopFactory.OwnerEmail, ShopFactory.OwnerPassword);
        Assert.Equal(HttpStatusCode.NoContent, (await CloseAsync(day, day)).Status);
        Assert.Equal("period_closed", (await CloseAsync(day.AddDays(-1), day.AddDays(1))).ErrorCode);
        Assert.Equal("period_closed", (await SpendAsync(1_000, "Fees", day: day)).ErrorCode);
        Assert.Empty((await BooksAsync("international", day, day)).Closed.Single().Changes);

        // The correction belongs to today, because the accountant has the old books already.
        await _shop.PostAsync($"/api/expenses/{expense}/reverse", new { id = Guid.NewGuid(), reason = "Wrong" });
        Assert.Equal(Today(), (await _shop.GetAsync<ExpensesResponse>($"/api/expenses?from={day:yyyy-MM-dd}&to={Today():yyyy-MM-dd}")).Expenses[0].Day);
        Assert.Empty((await BooksAsync("international", day, day)).Closed.Single().Changes);

        // Something can still arrive late, such as a sale of a till without a connection.
        var late = await _shop.SellOkAsync(book, 1, 100_000);
        await _shop.Database.ExecuteAsync($"UPDATE orders SET handed_over_at = handed_over_at - INTERVAL '2 days' WHERE id = '{late.Id}'");
        var state = (await BooksAsync("international", day, day)).Closed.Single();
        Assert.Equal(("sales.net", 100_000m, 200_000m), state.Changes.Where(c => c.Name == "sales.net").Select(c => (c.Name, c.Then, c.Now)).Single());

        Assert.Equal(HttpStatusCode.BadRequest, (await _shop.PostAsync($"/api/books/periods/{state.Id}/open", new { })).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync($"/api/books/periods/{state.Id}/open", new { reason = "A sale was missing" })).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await SpendAsync(1_000, "Fees", day: day)).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await CloseAsync(day, day)).Status);
        Assert.Equal(["A sale was missing", null], (await _shop.GetAsync<List<PeriodResponse>>("/api/books/periods")).OrderBy(p => p.ClosedAt).Select(p => p.OpenedWhy));
    }

    /// <summary>Revenue and cost belong to the day on which the customer got the goods, as in the sales report (rule 11.1).</summary>
    [Fact]
    public async Task The_cost_of_a_sale_is_in_the_same_period_as_the_sale()
    {
        var book = await _shop.AddBookAsync(price: 100_000, stock: 10, unitCost: 60_000);
        await _shop.OpenWebShopAsync();
        var sent = Today();
        var delivered = await _shop.SendAsync(await _shop.PlaceOkAsync(100_000, [(book, 1)]));
        var failed = await _shop.SendAsync(await _shop.PlaceOkAsync(100_000, [(book, 1)]));
        for (var i = 0; i < 5; i++)
        {
            // Short enough for the session, because the owner of an open web shop signs in with a passkey.
            _shop.Factory.Clock.Skip(TimeSpan.FromHours(10));
            await _shop.GetAsync<JsonElement>("/api/auth/me");
        }

        foreach (var (shipment, report) in new[] { (delivered, "Delivered"), (failed, "Failed") })
        {
            var reply = await _shop.ReportAsync(shipment, report, report == "Failed" ? "Nobody at home" : null);
            Assert.True(reply.Status == HttpStatusCode.OK, reply.Body);
        }

        await CompareWithReportAsync(sent, 0, 0);
        await CompareWithReportAsync(Today(), 100_000, 60_000);
        // Two books have left the stock on the first day, whatever became of them.
        Assert.Equal(480_000, Sheet(await BooksAsync("international", sent, sent), "Stock by product").Totals[^1].Number);
    }

    [Fact]
    public async Task A_late_sale_of_a_till_is_in_one_period_and_its_cash_counts_once()
    {
        var (till, owner) = await AddTillAsync();
        var book = await _shop.AddBookAsync(price: 80_000, stock: 5, unitCost: 50_000);
        await SkipAsync(TimeSpan.FromMinutes(5));
        var at = _shop.Factory.Clock.GetUtcNow();
        var sale = new
        {
            id = Guid.NewGuid(), tillId = till, number = "T1-000001", soldAt = at, soldBy = owner, pricesFrom = at.AddMinutes(-1), pricesIncludeTax = true, cashShiftId = _shop.ShiftId, total = 80_000,
            lines = new[] { new { variantId = book, quantity = 1, unitPrice = 80_000, taxRate = 0 } },
        };
        var sold = Today();
        await SkipAsync(TimeSpan.FromMinutes(1));
        // 1,000,000 was in it, and the money of the sale is in it, too.
        Assert.True((await _shop.PostAsync($"/api/cash-shifts/{_shop.ShiftId}/close", new { countedCash = 1_080_000, note = "Too much" })).Status < HttpStatusCode.BadRequest);
        await SkipAsync(TimeSpan.FromDays(2));
        Assert.Equal(1_080_000, Sheet(await BooksAsync("international", sold, sold), "Cash book").Totals[^1].Number);
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync("/api/offline-sales", sale)).Status);
        await CompareWithReportAsync(sold, 80_000, 50_000);
        await CompareWithReportAsync(Today(), 0, 0);
        var cash = Sheet(await BooksAsync("international", sold, sold), "Cash book");
        Assert.Equal(1_080_000, cash.Totals[^1].Number);
        Assert.DoesNotContain(cash.Rows, r => r.Cells.Any(c => c.Text?.Contains("Counted difference") == true));
        // The next period begins with the same.
        Assert.Equal(1_080_000, Sheet(await BooksAsync("international", Today(), Today()), "Cash book").Rows[0].Cells[^1].Number);

        // Cash that belongs to no shift is not in a drawer, but it is not forgotten.
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync("/api/offline-sales", sale with { id = Guid.NewGuid(), number = "T1-000002", cashShiftId = Guid.NewGuid() })).Status);
        var money = await BooksAsync("international", sold, sold);
        Assert.Equal(1_080_000, Sheet(money, "Cash book").Totals[^1].Number);
        Assert.Equal(80_000, Sheet(money, "Money by account").Rows.Single(r => r.Cells[0].Text == "NoShift").Cells[^1].Number);
    }

    [Fact]
    public async Task The_cash_book_is_what_the_drawer_holds_also_between_shifts()
    {
        await _shop.PostAsync("/api/cash-movements", new { id = Guid.NewGuid(), cashShiftId = _shop.ShiftId, kind = "Removed", amount = 300_000, reason = "Rent" });
        Assert.Equal(700_000, await CashAsync(Today()));
        Assert.True((await _shop.PostAsync($"/api/cash-shifts/{_shop.ShiftId}/close", new { countedCash = 690_000, note = "Missing" })).Status < HttpStatusCode.BadRequest);
        Assert.Equal(690_000, await CashAsync(Today()));
        var register = (await _shop.GetShiftAsync()).Register;
        await SkipAsync(TimeSpan.FromDays(1));
        var opened = await _shop.PostAsync("/api/cash-shifts", new { id = Guid.NewGuid(), locationId = _shop.LocationId, register, openingFloat = 100_000 });
        Assert.True(opened.Status < HttpStatusCode.BadRequest, opened.Body);
        Assert.Equal(100_000, await CashAsync(Today()));
        Assert.Equal(690_000, await CashAsync(Today().AddDays(-1)));

        async Task<decimal?> CashAsync(DateOnly day) => Sheet(await BooksAsync("vn-household-income", day, day), "S2e-HKD Tiền mặt").Totals[^1].Number;
    }

    [Fact]
    public async Task Goods_name_the_right_order_after_an_exchange_and_a_serial_number_sold_twice_costs_twice()
    {
        await _shop.Owner.PublishAsync(new Change("books", "own", JsonNode.Parse("""
            {"name":"Own","period":"month","sheets":[{"title":"G","book":"goods","by":"line","kinds":["Sale","Return"],"columns":[{"title":"d","value":"document"},{"title":"k","value":"kind"}]}],"figures":[]}
            """)!.AsObject()));
        var (one, two) = (await _shop.AddBookAsync(price: 100_000, stock: 5), await _shop.AddBookAsync(price: 100_000, stock: 5));
        var old = await _shop.SellOkAsync(one, 1, 100_000);
        var id = Guid.NewGuid();
        var exchanged = await _shop.PostAsync("/api/exchanges", new
        {
            id, orderId = old.Id, returnedLines = new[] { new { orderLineId = old.Lines[0].Id, quantity = 1, condition = "Resellable" } }, lines = new[] { new { variantId = two, quantity = 1 } }, expectedDifference = 0,
        });
        Assert.True(exchanged.Status == HttpStatusCode.Created, exchanged.Body);
        var rows = (await BooksAsync("own")).Sheets[0].Rows.Select(r => (r.Cells[0].Text, r.Cells[1].Text)).ToHashSet();
        Assert.Equal([(old.Number, "Sale"), (old.Number, "Return"), ((await _shop.GetOrderAsync(id)).Number, "Sale")], rows);

        var (till, owner) = await AddTillAsync();
        var phone = await _shop.AddPhoneAsync(5_000_000, "A1", "A2");
        await _shop.SellSerialAsync(phone, "A1", 5_000_000);
        var at = _shop.Factory.Clock.GetUtcNow();
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync("/api/offline-sales", new
        {
            id = Guid.NewGuid(), tillId = till, number = "T1-000001", soldAt = at, soldBy = owner, pricesFrom = at.AddMinutes(-1), pricesIncludeTax = true, cashShiftId = _shop.ShiftId, total = 5_000_000,
            lines = new[] { new { variantId = phone, serial = "A1", quantity = 1, unitPrice = 5_000_000, taxRate = 0 } },
        })).Status);
        await CompareWithReportAsync(Today());
    }

    [Fact]
    public async Task Paying_a_tax_is_no_cost_but_leaves_the_bank()
    {
        await SpendAsync(500_000, "Taxes");
        await SpendAsync(9_000_000, "PaidTaxes");
        var books = await BooksAsync("international");
        Assert.Equal(500_000, Figure(books, "Expenses without tax"));
        Assert.Equal(-9_500_000, Sheet(books, "Bank book").Totals[^1].Number);
    }

    /// <summary>Somebody who closes months and looks at a quarter still sees what changed in a month.</summary>
    [Fact]
    public async Task Every_closed_period_says_what_changed_whatever_days_somebody_looks_at()
    {
        var day = Today();
        await SkipAsync(TimeSpan.FromDays(3));
        var (first, second) = (Guid.NewGuid(), Guid.NewGuid());
        Assert.Equal(HttpStatusCode.NoContent, (await CloseAsync(first, day)).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await CloseAsync(second, day.AddDays(1))).Status);
        // It belongs to an open day, but the closed ones after it end with less money.
        Assert.Equal(HttpStatusCode.NoContent, (await SpendAsync(500_000, "Rent", day: day.AddDays(-1))).Status);
        var closed = (await BooksAsync("international", day.AddDays(-5), day.AddDays(2))).Closed;
        Assert.Equal([first, second], closed.Select(c => c.Id));
        Assert.All(closed, c => Assert.Equal(("balance Bank", 0m, -500_000m), c.Changes.Select(x => (x.Name, x.Then, x.Now)).Single()));

        // An old answer does not say that open books are closed.
        await _shop.PostAsync($"/api/books/periods/{first}/open", new { reason = "Rent" });
        Assert.Equal("request_id_reused", (await CloseAsync(first, day)).ErrorCode);

        Task<Reply> CloseAsync(Guid id, DateOnly on) => _shop.PostAsync("/api/books/periods", new { id, from = on, to = on });
    }

    [Fact]
    public async Task A_yearly_limit_begins_again_with_every_year()
    {
        var book = await _shop.AddBookAsync(price: 600_000_000, stock: 10);
        var year = _shop.Factory.Clock.GetUtcNow().Year + 1;
        await SkipAsync(new DateTimeOffset(year, 12, 20, 5, 0, 0, TimeSpan.Zero) - _shop.Factory.Clock.GetUtcNow());
        await _shop.SellOkAsync(book, 1, 600_000_000);
        await SkipAsync(TimeSpan.FromDays(20));
        await _shop.SellOkAsync(book, 1, 600_000_000);
        const string Above = "Phần doanh thu vượt 1 tỷ đồng tính từ đầu năm";
        Assert.Equal(0, Figure(await BooksAsync("vn-household-revenue", new DateOnly(year, 12, 1), new DateOnly(year + 1, 1, 31)), Above));
        await _shop.SellOkAsync(book, 1, 600_000_000);
        Assert.Equal(200_000_000, Figure(await BooksAsync("vn-household-revenue", new DateOnly(year, 12, 1), new DateOnly(year + 1, 1, 31)), Above));
    }

    [Fact]
    public async Task Huge_percentages_and_odd_texts_never_stop_the_books()
    {
        await _shop.SellOkAsync(await _shop.AddBookAsync(price: 100_000, stock: 5), 1, 100_000);
        var figures = new JsonArray(new JsonObject { ["key"] = "f0", ["title"] = "Start", ["sum"] = "sales.net" });
        for (var i = 1; i < 50; i++)
        {
            figures.Add(new JsonObject { ["key"] = $"f{i}", ["title"] = $"Times {i}", ["add"] = new JsonArray($"f{i - 1}"), ["percent"] = 1000 });
        }

        await _shop.Owner.PublishAsync(new Change("books", "own", new JsonObject
        {
            ["name"] = "Own", ["period"] = "month", ["figures"] = figures, ["about"] = "_x0041_",
            ["sheets"] = new JsonArray(new JsonObject { ["title"] = "History", ["book"] = "sales", ["by"] = "line", ["columns"] = new JsonArray(new JsonObject { ["title"] = "n", ["value"] = "net" }) }),
        }));
        Assert.True((await BooksAsync("own")).Figures[^1].Amount > 0);
        var file = await _shop.Owner.PostAsJsonAsync("/api/books/file", new { pack = "own", from = Today(), to = Today() });
        using var zip = new ZipArchive(await file.Content.ReadAsStreamAsync());
        Assert.Contains("_x005F_x0041_", await new StreamReader(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open()).ReadToEndAsync());
        Assert.DoesNotContain("\"History\"", await new StreamReader(zip.GetEntry("xl/workbook.xml")!.Open()).ReadToEndAsync());
    }

    /// <summary>An accountant in Vietnam does not have to read English.</summary>
    [Fact]
    public async Task A_form_describes_everything_in_its_own_language()
    {
        await SellAllKindsAsync();
        await SpendAsync(50_000, "Rent", text: "Quầy hàng");
        var books = await BooksAsync("vn-household-income");
        var texts = books.Sheets.SelectMany(s => s.Rows).SelectMany(r => r.Cells).Select(c => c.Text).OfType<string>().ToHashSet();
        Assert.Superset(new HashSet<string> { "Bán tại quầy", "Đơn từ web bán hàng", "Hàng bán bị trả lại", "Khách trả tiền", "Tiền thuê", "Quầy hàng", "Số dư đầu kỳ", "Bỏ vào két Main trước ca" }, texts);
    }

    /// <summary>Two people at the same moment: an expense never slips into books that are being closed.</summary>
    [Fact]
    public async Task An_expense_and_a_closing_wait_for_each_other()
    {
        var day = Today();
        _shop.Factory.Clock.Skip(TimeSpan.FromDays(2));
        await _shop.Owner.SignInAsync(ShopFactory.OwnerEmail, ShopFactory.OwnerPassword);
        for (var i = 0; i < 5; i++)
        {
            var from = day.AddDays(-i);
            var replies = await Task.WhenAll(_shop.PostAsync("/api/books/periods", new { id = Guid.NewGuid(), from, to = from }), SpendAsync(1_000, "Fees", day: from));
            Assert.Equal(HttpStatusCode.NoContent, replies[0].Status);
            Assert.Empty((await BooksAsync("international", from, from)).Closed.Single().Changes);
        }
    }

    [Fact]
    public async Task Only_somebody_who_keeps_the_books_of_the_whole_shop_sees_them()
    {
        var clerk = await _shop.AddStaffAsync([Permission.ViewReports, Permission.ViewCosts]);
        Assert.Equal(HttpStatusCode.Forbidden, (await clerk.Client.GetAsync("/api/books?pack=international")).StatusCode);
        var keeper = await _shop.AddStaffAsync([Permission.KeepBooks]);
        foreach (var path in new[] { "/api/books?pack=international", "/api/expenses", "/api/books/periods" })
        {
            var reply = await keeper.Client.GetAsync(path);
            Assert.Equal(HttpStatusCode.Forbidden, reply.StatusCode);
            Assert.Contains("whole shop", await reply.Content.ReadAsStringAsync());
        }
    }

    [Theory]
    [InlineData("""{"name":"x","period":"month","sheets":[{"title":"a","book":"sales","by":"line","columns":[{"title":"b","value":"weather"}]}],"figures":[]}""", "not a set of books")]
    [InlineData("""{"name":"x","period":"month","sheets":[{"title":"a","book":"sales","by":"line","columns":[{"title":"b","value":"net"}]}],"figures":[{"key":"a","title":"A","sum":"sales.nett"}]}""", "There is no sum")]
    [InlineData("""{"name":"x","period":"month","sheets":[null],"figures":[]}""", "empty item")]
    [InlineData("""{"name":"x","period":"month","sheets":[{"title":"a","book":"sales","by":"line","columns":[null]}],"figures":[]}""", "empty item")]
    [InlineData("""{"name":"x","period":"month","sheets":[{"title":"a","columns":[{"title":"b","value":"net"}]}],"figures":[]}""", "not a set of books")]
    [InlineData("""{"name":"x","period":"month","sheets":[{"title":"a","book":"sales","by":"line","columns":[{"title":"b"}]}],"figures":[]}""", "not a set of books")]
    [InlineData("""{"name":"x","period":"month","sheets":[{"title":"a","book":"sales","by":"line","columns":[{"title":"b","value":"balance"}]}],"figures":[]}""", "cannot show")]
    [InlineData("""{"name":"x","period":"month","sheets":[{"title":"a","book":"sales","by":"product","columns":[{"title":"b","value":"net"}]}],"figures":[]}""", "one row for each product")]
    [InlineData("""{"name":"x","period":"month","sheets":[{"title":"a","book":"money","by":"line","accounts":["cash"],"columns":[{"title":"b","value":"in"}]}],"figures":[]}""", "The accounts of")]
    [InlineData("""{"name":"x","period":"month","sheets":[{"title":"a","book":"sales","by":"line","kinds":["sale"],"columns":[{"title":"b","value":"net"}]}],"figures":[]}""", "The kinds of")]
    [InlineData("""{"name":"x","period":"month","sheets":[{"title":"a","book":"sales","by":"line","columns":[{"title":"b","value":"net"}]}],"figures":[{"key":"a","title":"A","sum":"purchases.net","taxRate":10}]}""", "has none")]
    [InlineData("""{"name":"x","period":"month","sheets":[{"title":"a","book":"sales","by":"line","columns":[{"title":"b","value":"net"}]}],"figures":[{"key":"a","title":"A","sum":"sales.net"},{"key":"b","title":"B","add":["a"],"taxRate":10}]}""", "if it begins with a sum")]
    [InlineData("""{"name":"x","period":"month","sheets":[{"title":"a","book":"sales","by":"line","columns":[{"title":"b","value":"net"}]}],"figures":[{"key":"a","title":"A","add":["b"]},{"key":"b","title":"B","sum":"sales.net"}]}""", "come before it")]
    [InlineData("""{"name":"x","period":"day","sheets":[],"figures":[]}""", "The period is")]
    public async Task Own_books_that_make_no_sense_are_refused(string value, string message)
    {
        var draft = await _shop.PostAsync("/api/configuration/drafts", new { title = "Books", changes = new[] { new { section = "books", key = "own", value = JsonNode.Parse(value) } } });
        Assert.Contains(message, string.Join(" ", draft.Read<DraftResponse>().Problems.Select(p => p.Message)));
    }

    [Fact]
    public async Task A_shop_changes_a_rate_without_code()
    {
        var book = await _shop.AddBookAsync(price: 100_000, stock: 10);
        await _shop.SellOkAsync(book, 1, 100_000);
        var copy = Copy((await _shop.GetAsync<BookPacksResponse>("/api/books/packs")).Packs.Single(p => p.Key == "vn-household-revenue"));
        copy["figures"]![1]!["percent"] = 5;
        await _shop.Owner.PublishAsync(new Change("books", "vn-household-revenue", copy));
        Assert.True((await _shop.GetAsync<BookPacksResponse>("/api/books/packs")).Packs.Single(p => p.Key == "vn-household-revenue").IsOwn);
        Assert.Equal(5_000, (await BooksAsync("vn-household-revenue")).Figures[1].Amount);
    }

    private static JsonObject Copy(PackResponse pack) => pack.Definition.DeepClone().AsObject();

    /// <summary>With tax, discounts, a return, broken goods, the web shop, an exchange and more or less cash.</summary>
    private async Task SellAllKindsAsync()
    {
        var type = await _shop.AddTypeAsync("tea", new { name = "Tea", taxRate = 10, attributes = Array.Empty<object>() });
        var made = await _shop.PostAsync("/api/products", new { productTypeId = type.Id, name = "Green tea", sku = $"T-{Guid.NewGuid():N}", price = 110_000 });
        var tea = JsonSerializer.Deserialize<JsonElement>(made.Body).GetProperty("variants")[0].GetProperty("id").GetGuid();
        var book = await _shop.AddBookAsync(price: 80_000, stock: 30, unitCost: 33_333);
        await _shop.ReceiveAsync(tea, 10, 40_000);
        await _shop.ReceiveAsync(book, 7, 41_234);
        await _shop.OpenWebShopAsync();
        await _shop.SetAsync("web-delivery-fee", 30_000);

        var mixed = await _shop.SellAsync(Guid.NewGuid(), 460_000, (book, 3), (tea, 2));
        Assert.True(mixed.Status == HttpStatusCode.Created, mixed.Body);
        var order = mixed.Read<OrderResponse>();
        Assert.Equal(HttpStatusCode.Created, (await _shop.ReturnPartAsync(order, 1)).Status);
        var damaged = await _shop.ReturnPartAsync(order, 1, line: 1, condition: "Damaged");
        Assert.True(damaged.Status == HttpStatusCode.Created, damaged.Body);
        var web = await _shop.PlaceOkAsync(110_000, [(book, 1)]);
        await _shop.ReportAsync(await _shop.SendAsync(web), "Delivered");
        var moved = await _shop.PostAsync("/api/cash-movements", new { id = Guid.NewGuid(), cashShiftId = _shop.ShiftId, kind = "Removed", amount = 20_000, reason = "Tape" });
        Assert.True(moved.Status == HttpStatusCode.Created, moved.Body);
    }

    /// <summary>The books and the sales report always say the same about a day.</summary>
    private async Task CompareWithReportAsync(DateOnly day, decimal? net = null, decimal? cost = null)
    {
        var (books, sales) = (await BooksAsync("international", day, day), (await _shop.GetAsync<SalesReport>($"/api/reports/sales?from={day:yyyy-MM-dd}&to={day:yyyy-MM-dd}")).Total);
        Assert.Equal((sales.Net + sales.DeliveryFees, sales.Cost), (Figure(books, "Revenue without tax"), Figure(books, "Cost of the goods that were sold")));
        Assert.Equal((net ?? sales.Net, cost ?? sales.Cost), (sales.Net, sales.Cost));
    }

    private async Task<(Guid Till, Guid Owner)> AddTillAsync()
    {
        var till = Guid.NewGuid();
        await _shop.PostAsync("/api/offline-tills", new { id = till, locationId = _shop.LocationId, name = "Front desk" });
        await _shop.Owner.ConfirmAsync();
        await _shop.PostAsync($"/api/offline-tills/{till}/allow", new { });
        return (till, (await _shop.GetAsync<JsonElement>("/api/auth/me")).GetProperty("id").GetGuid());
    }

    private async Task SkipAsync(TimeSpan time)
    {
        _shop.Factory.Clock.Skip(time);
        var signedIn = await _shop.Owner.SignInAsync(ShopFactory.OwnerEmail, ShopFactory.OwnerPassword);
        Assert.True(signedIn.Status == HttpStatusCode.NoContent, signedIn.Body);
    }

    private Task<Reply> SpendAsync(decimal total, string kind, string paidFrom = "Bank", decimal taxRate = 0, DateOnly? day = null, Guid? id = null, string text = "Something") => _shop.PostAsync("/api/expenses", new
    {
        id = id ?? Guid.NewGuid(), day = day ?? Today(), kind, text, total, taxRate, paidFrom,
    });

    private DateOnly Today() => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_shop.Factory.Clock.GetUtcNow(), TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh")).DateTime);

    private Task<BooksResponse> BooksAsync(string pack, DateOnly? from = null, DateOnly? to = null) =>
        _shop.GetAsync<BooksResponse>($"/api/books?pack={pack}" + (from is null ? "" : $"&from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}"));

    private static decimal Figure(BooksResponse books, string title) => books.Figures.Single(f => f.Title == title).Amount;

    private static SheetResponse Sheet(BooksResponse books, string title) => books.Sheets.Single(s => s.Title == title);

    /// <summary>Reads the file like a spreadsheet does, and gives the text of every sheet.</summary>
    private async Task<(string Name, List<string> Sheets)> FileAsync(string pack)
    {
        using var response = await _shop.Owner.PostAsync("/api/books/file", JsonContent.Create(new { pack }));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var zip = new ZipArchive(await response.Content.ReadAsStreamAsync());
        var sheets = zip.Entries.Where(e => e.FullName.StartsWith("xl/worksheets/", StringComparison.Ordinal)).Select(e =>
        {
            using var stream = e.Open();
            return XDocument.Load(stream).Root!.Value;
        }).ToList();
        return (response.Content.Headers.ContentDisposition!.FileNameStar!, sheets);
    }
}
