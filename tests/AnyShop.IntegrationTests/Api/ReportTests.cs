using System.Net;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Infrastructure.Data;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Inventory.Application.Reports.GetStockReport;
using AnyShop.Modules.Orders.Application.Reports.GetLastSales;
using AnyShop.Modules.Orders.Application.Reports.GetSalesReport;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Payments.Application.Reports.GetMoneyReport;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.IntegrationTests.Api;

/// <summary>The figures of the shop, and on which day they count (rule 10.5).</summary>
public sealed class ReportTests : IAsyncLifetime
{
    private Shop _shop = null!;

    public async ValueTask InitializeAsync()
    {
        _shop = await Shop.StartAsync();
        // Noon in Vietnam, so nothing here depends on when the test runs.
        var now = _shop.Factory.Clock.GetUtcNow();
        await SkipAsync(now.Date.AddDays(1).AddHours(5) - now.UtcDateTime);
    }

    public ValueTask DisposeAsync() => _shop.DisposeAsync();

    [Fact]
    public async Task Sales_returns_costs_and_profit_add_up()
    {
        var (book, other) = (await _shop.AddBookAsync(stock: 10), await _shop.AddBookAsync(price: 200_000, stock: 10, unitCost: 120_000));
        await _shop.SellOkAsync(book, 3, 240_000);
        var second = await _shop.SellOkAsync(other, 2, 400_000);
        await _shop.ReturnPartAsync(second, 1);
        await SkipAsync(TimeSpan.FromDays(1));
        await _shop.ReturnPartAsync(second, 1, condition: "Damaged");
        var today = (await SalesAsync()).Today;

        var report = await SalesAsync(today.AddDays(-1), today);
        // One piece came back broken, so the shop paid for it and has nothing.
        Assert.Equal((2, 640_000m, 400_000m, 240_000m, 270_000m, -30_000m),
            (report.Total.Orders, report.Total.Sold, report.Total.Returned, report.Total.Net, report.Total.Cost!.Value, report.Total.Profit!.Value));
        Assert.Equal([(640_000m, 200_000m), (0m, 200_000m)], report.Days.Select(d => (d.Figures.Sold, d.Figures.Returned)));
        Assert.Equal((report.Total.Net, report.Total.Profit), (report.Days.Sum(d => d.Figures.Net), report.Days.Sum(d => d.Figures.Profit)));
        Assert.Equal((report.Total.Net, report.Total.Profit), (report.Products.Sum(p => p.Net), report.Products.Sum(p => p.Profit)));
        Assert.Equal([(book, 3m), (other, 0m)], report.Products.Select(p => (p.VariantId, p.Quantity)));

        var money = await _shop.GetAsync<MoneyReport>($"/api/reports/money?from={today.AddDays(-1):O}&to={today:O}");
        Assert.Equal(("Cash", 640_000m, 400_000m), (money.Methods!.Single().Method, money.Methods!.Single().Received, money.Methods!.Single().PaidBack));
        Assert.Empty(money.Shifts);
        await _shop.PostAsync($"/api/cash-shifts/{_shop.ShiftId}/close", new { countedCash = 1, note = "Empty" });
        var shift = (await _shop.GetAsync<MoneyReport>("/api/reports/money")).Shifts.Single();
        Assert.Equal((1, shift.Counted - shift.Expected), (shift.Counted, shift.Difference));

        var stock = await _shop.GetAsync<StockReport>("/api/reports/stock");
        Assert.Equal([(9m, 1_080_000m), (7m, 350_000m)], stock.Products.Select(p => (p.OnHand, p.Value!.Value)));
        Assert.Equal(1_430_000, stock.Value);
    }

    /// <summary>A sale counts when the customer gets the goods, and never if the delivery failed.</summary>
    [Fact]
    public async Task An_online_order_counts_on_the_day_it_arrives()
    {
        await _shop.OpenWebShopAsync(withBankAccount: false);
        var book = await _shop.AddBookAsync(stock: 5);
        var (good, bad) = (await _shop.PlaceOkAsync(80_000, [(book, 1)]), await _shop.PlaceOkAsync(80_000, [(book, 1)]));
        var (first, second) = (await _shop.SendAsync(good), await _shop.SendAsync(bad));
        Assert.Equal(0, (await SalesAsync()).Total.Orders);
        await _shop.ReportAsync(first, "Delivered");
        await _shop.ReportAsync(second, "Failed", "Nobody at home");
        var line = (await _shop.GetOrderAsync(bad)).Lines[0].Id;
        Assert.True((int)(await _shop.PostAsync($"/api/shipments/{second}/came-back", new
        {
            id = Guid.NewGuid(), lines = new[] { new { orderLineId = line, quantity = 1, condition = "Resellable" } },
        })).Status < 300);
        var total = (await SalesAsync()).Total;
        Assert.Equal((1, 80_000m, 0m), (total.Orders, total.Sold, total.Returned));
    }

    /// <summary>The carrier lost or broke it: nobody bought it, but the shop paid for it.</summary>
    [Theory]
    [InlineData("Lost")]
    [InlineData("Damaged")]
    public async Task Goods_that_a_carrier_lost_or_broke_cost_the_shop(string condition)
    {
        await _shop.OpenWebShopAsync(withBankAccount: false);
        var book = await _shop.AddBookAsync(stock: 5);
        var order = await _shop.PlaceOkAsync(80_000, [(book, 1)]);
        var shipment = await _shop.SendAsync(order);
        await _shop.ReportAsync(shipment, "Failed", "An accident");
        await SkipAsync(TimeSpan.FromDays(1));
        Assert.True((int)(await _shop.PostAsync($"/api/shipments/{shipment}/came-back", new
        {
            id = Guid.NewGuid(), lines = new[] { new { orderLineId = (await _shop.GetOrderAsync(order)).Lines[0].Id, quantity = 1, condition } },
        })).Status < 300);
        var report = await SalesAsync();
        Assert.Equal((0, 0m, 0m, 0m, 50_000m, -50_000m),
            (report.Total.Orders, report.Total.Sold, report.Total.Returned, report.Total.Net, report.Total.Cost!.Value, report.Total.Profit!.Value));
        Assert.Equal((0m, -50_000m), (Assert.Single(report.Products).Quantity, report.Products[0].Profit!.Value));
        Assert.Empty(await _shop.GetAsync<List<LastSale>>("/api/reports/last-sales"));
    }

    /// <summary>The average cost has more digits than the currency, so every line is rounded, and its parts add up.</summary>
    [Fact]
    public async Task The_profit_is_the_same_as_on_the_orders_to_the_last_unit()
    {
        var book = await _shop.AddBookAsync(stock: 2);
        await _shop.ReceiveAsync(book, 1, 50_001);
        var order = await _shop.SellOkAsync(book, 3, 240_000);
        var profit = (await _shop.GetOrderAsync(order.Id)).Lines[0].Profit!.Value;
        Assert.Equal(89_999m, profit);
        Assert.Equal((150_001m, profit), ((await SalesAsync()).Total.Cost!.Value, (await SalesAsync()).Total.Profit!.Value));
        for (var left = 2; left >= 0; left--)
        {
            await _shop.ReturnPartAsync(order, 1);
            var report = await SalesAsync();
            var cost = report.Total.Cost!.Value;
            Assert.Equal((decimal.Truncate(cost), report.Total.Profit), (cost, report.Products[0].Profit));
            Assert.InRange(cost, (left * 50_000m), (left * 50_000m) + 1);
        }

        Assert.Equal((0m, 0m, 0m), ((await SalesAsync()).Total.Net, (await SalesAsync()).Total.Cost!.Value, (await SalesAsync()).Total.Profit!.Value));
    }

    [Fact]
    public async Task All_products_are_in_the_report_so_they_add_up_to_the_total()
    {
        for (var i = 0; i < 101; i++)
        {
            await _shop.SellOkAsync(await _shop.AddBookAsync(stock: 1));
        }

        var report = await SalesAsync();
        Assert.Equal((101, 8_080_000m, 8_080_000m), (report.Products.Count, report.Total.Net, report.Products.Sum(p => p.Net)));
    }

    /// <summary>What the migration fills in for old orders must be what new orders get.</summary>
    [Fact]
    public async Task The_migration_finds_the_day_of_old_orders()
    {
        await _shop.OpenWebShopAsync(withBankAccount: false);
        var book = await _shop.AddBookAsync(stock: 5);
        await _shop.SellOkAsync(book);
        var (delivered, open) = (await _shop.PlaceOkAsync(80_000, [(book, 1)]), await _shop.PlaceOkAsync(80_000, [(book, 1)]));
        var shipment = await _shop.SendAsync(delivered);
        await _shop.SendAsync(open);
        await SkipAsync(TimeSpan.FromDays(1));
        await _shop.ReportAsync(shipment, "Delivered");

        await using var scope = _shop.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AnyShopDbContext>();
        var before = await ReadAsync();
        // An offline sale arrives later than it was made, so its goods left the stock later in the books.
        await db.Database.ExecuteSqlRawAsync("UPDATE orders SET handed_over_at = NULL");
        var update = Regex.Match(await File.ReadAllTextAsync(MigrationFile()), "\"\"\"(?<sql>.*?)\"\"\"", RegexOptions.Singleline).Groups["sql"].Value;
        await db.Database.ExecuteSqlRawAsync(update);
        var after = await ReadAsync();
        Assert.Equal((3, 1), (before.Count, before.Count(o => o.At is null)));
        Assert.All(before.Zip(after), pair => Assert.Equal(pair.First.At is null, pair.Second.At is null));
        Assert.All(before.Zip(after).Where(p => p.First.At is not null), p => Assert.Equal(p.First.At!.Value, p.Second.At!.Value, TimeSpan.FromSeconds(5)));

        async Task<List<(Guid Id, DateTimeOffset? At)>> ReadAsync() =>
            [.. (await db.Set<Order>().AsNoTracking().OrderBy(o => o.Id).Select(o => new { o.Id, o.HandedOverAt }).ToListAsync()).Select(o => (o.Id, o.HandedOverAt))];

        static string MigrationFile([CallerFilePath] string here = "") =>
            Directory.GetFiles(Path.Combine(Path.GetDirectoryName(here)!, "../../../src/API/AnyShop.Api/Migrations"), "*_Reports.cs").Single();
    }

    [Fact]
    public async Task The_shop_decides_when_its_day_begins()
    {
        await _shop.SetAsync("day-start-hour", 4);
        var book = await _shop.AddBookAsync(stock: 5);
        var evening = (await SalesAsync()).Today;
        // One o'clock at night in Vietnam. For this bar, it is still the evening before.
        await SkipAsync(TimeSpan.FromHours(13));
        await _shop.SellOkAsync(book);
        Assert.Equal((evening, 1), ((await SalesAsync()).Today, (await SalesAsync()).Total.Orders));
        await SkipAsync(TimeSpan.FromHours(3));
        Assert.Equal((evening.AddDays(1), 0), ((await SalesAsync()).Today, (await SalesAsync()).Total.Orders));
        Assert.Equal([1, 0], (await SalesAsync(evening, evening.AddDays(1))).Days.Select(d => d.Figures.Orders));
        await _shop.SetAsync("day-start-hour", 0);
        Assert.Equal([0, 1], (await SalesAsync(evening, evening.AddDays(1))).Days.Select(d => d.Figures.Orders));
    }

    /// <summary>Days with 23 and 25 hours, a skipped midnight, and zones that are not a whole hour away.</summary>
    [Fact]
    public void Every_moment_belongs_to_exactly_one_day()
    {
        foreach (var zone in ShopFormat.TimeZone.Choices)
        {
            foreach (var hour in new[] { 0, 2, 4 })
            {
                var calendar = new BusinessCalendar(TimeZoneInfo.FindSystemTimeZoneById(zone), hour);
                for (var day = new DateOnly(2026, 1, 1); day.Year == 2026; day = day.AddDays(1))
                {
                    var (start, end) = (calendar.StartOf(day), calendar.StartOf(day.AddDays(1)));
                    Assert.True(end - start is { TotalHours: >= 22 and <= 26 }, $"{zone} {day} {hour}");
                    Assert.True(start.Minute % 15 == 0);
                    foreach (var moment in new[] { start, start.AddHours(1), end.AddMinutes(-15) })
                    {
                        Assert.True(calendar.DayOf(moment) == day, $"{zone} {hour}: {moment:O} should be {day:O}, not {calendar.DayOf(moment):O}");
                    }
                }
            }
        }
    }

    [Fact]
    public async Task Staff_see_reports_of_their_locations_and_the_profit_only_with_permission()
    {
        var book = await _shop.AddBookAsync(stock: 5);
        await _shop.SellOkAsync(book);
        var (clerk, seller) = (await _shop.AddStaffAsync([Permission.ViewReports]), await _shop.AddStaffAsync([Permission.Sell, Permission.ViewCosts]));
        var elsewhere = await _shop.AddStaffAsync([Permission.ViewReports, Permission.ViewCosts], locationId: await _shop.AddLocationAsync());
        foreach (var name in new[] { "sales", "money", "stock" })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await seller.Client.SendAsync(HttpMethod.Get, $"/api/reports/{name}")).Status);
        }

        var seen = (await clerk.Client.SendAsync(HttpMethod.Get, "/api/reports/sales")).Read<SalesReport>();
        Assert.Equal((80_000m, null, null, null), (seen.Total.Net, seen.Total.Cost, seen.Total.Profit, seen.Products[0].Profit));
        Assert.Equal((null, null), ((await clerk.Client.SendAsync(HttpMethod.Get, "/api/reports/stock")).Read<StockReport>().Value,
            (await clerk.Client.SendAsync(HttpMethod.Get, "/api/reports/money")).Read<MoneyReport>().Methods));
        Assert.Equal(0, (await elsewhere.Client.SendAsync(HttpMethod.Get, $"/api/reports/sales?locationId={_shop.LocationId}")).Read<SalesReport>().Total.Orders);
        Assert.Empty((await elsewhere.Client.SendAsync(HttpMethod.Get, "/api/reports/stock")).Read<StockReport>().Products);

        foreach (var wrong in new[] { "from=2026-02-02&to=2026-02-01", "from=2025-01-01&to=2026-06-01", "from=0001-01-01&to=0001-01-01" })
        {
            Assert.Contains("\"from\"", (await _shop.Owner.SendAsync(HttpMethod.Get, $"/api/reports/sales?{wrong}")).Body);
        }
    }

    private async Task SkipAsync(TimeSpan time)
    {
        _shop.Factory.Clock.Skip(time);
        await _shop.Owner.SignInAsync(ShopFactory.OwnerEmail, ShopFactory.OwnerPassword);
        await _shop.Owner.ConfirmAsync();
    }

    private Task<SalesReport> SalesAsync(DateOnly? from = null, DateOnly? to = null) =>
        _shop.GetAsync<SalesReport>(from is null ? "/api/reports/sales" : $"/api/reports/sales?from={from:O}&to={to:O}");
}
