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
        Assert.Equal(cash.Expected - cash.OpeningFloat, Sheet(books, "Cash book").Totals[^1].Number);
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
        var packs = await _shop.GetAsync<List<PackResponse>>("/api/books/packs");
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
        Assert.Equal([(-50_000m, false), (50_000m, true)], (await _shop.GetAsync<List<ExpenseResponse>>("/api/expenses")).Select(e => (e.Total, e.IsReversed)));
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
        Assert.Empty((await BooksAsync("international", day, day)).Closed!.Changes);

        // The correction belongs to today, because the accountant has the old books already.
        await _shop.PostAsync($"/api/expenses/{expense}/reverse", new { id = Guid.NewGuid(), reason = "Wrong" });
        Assert.Equal(Today(), (await _shop.GetAsync<List<ExpenseResponse>>($"/api/expenses?from={day:yyyy-MM-dd}&to={Today():yyyy-MM-dd}"))[0].Day);
        Assert.Empty((await BooksAsync("international", day, day)).Closed!.Changes);

        // Something can still arrive late, such as a sale of a till without a connection.
        var late = await _shop.SellOkAsync(book, 1, 100_000);
        await _shop.Database.ExecuteAsync($"UPDATE orders SET handed_over_at = handed_over_at - INTERVAL '2 days' WHERE id = '{late.Id}'");
        var state = (await BooksAsync("international", day, day)).Closed!;
        Assert.Equal(("sales.net", 100_000m, 200_000m), state.Changes.Where(c => c.Name == "sales.net").Select(c => (c.Name, c.Then, c.Now)).Single());

        Assert.Equal(HttpStatusCode.BadRequest, (await _shop.PostAsync($"/api/books/periods/{state.Id}/open", new { })).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync($"/api/books/periods/{state.Id}/open", new { reason = "A sale was missing" })).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await SpendAsync(1_000, "Fees", day: day)).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await CloseAsync(day, day)).Status);
        Assert.Equal(["A sale was missing", null], (await _shop.GetAsync<List<PeriodResponse>>("/api/books/periods")).OrderBy(p => p.ClosedAt).Select(p => p.OpenedWhy));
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
            Assert.Empty((await BooksAsync("international", from, from)).Closed!.Changes);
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
        var copy = Copy((await _shop.GetAsync<List<PackResponse>>("/api/books/packs")).Single(p => p.Key == "vn-household-revenue"));
        copy["figures"]![1]!["percent"] = 5;
        await _shop.Owner.PublishAsync(new Change("books", "vn-household-revenue", copy));
        Assert.True((await _shop.GetAsync<List<PackResponse>>("/api/books/packs")).Single(p => p.Key == "vn-household-revenue").IsOwn);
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
