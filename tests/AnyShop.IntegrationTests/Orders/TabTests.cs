using AnyShop.Modules.Identity.Application.Staff.GetAccountWork;
using System.Net;
using AnyShop.Common.Application.Access;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Orders.Application.CounterSales.QuoteSale;
using AnyShop.Modules.Orders.Application.Orders.GetOrder;
using AnyShop.Modules.Orders.Application.Tabs;

namespace AnyShop.IntegrationTests.Orders;

/// <summary>Rule 5.22: a table orders several times and pays at the end.</summary>
public sealed class TabTests : IAsyncLifetime
{
    private Shop _shop = null!;
    private Guid _tea;

    public async ValueTask InitializeAsync()
    {
        _shop = await Shop.StartAsync();
        _tea = await _shop.AddTeaAsync();
        await _shop.SetAsync("uses-tabs", true);
    }

    public ValueTask DisposeAsync() => _shop.DisposeAsync();

    [Fact]
    public async Task A_table_orders_twice_and_pays_once()
    {
        var (table, water) = (Guid.NewGuid(), await _shop.AddBookAsync(price: 10_000, stock: 5));
        await OrderAsync(table, "Table 4", Tea(1, "topping/pearls"));
        await OrderAsync(table, "Table 4", Tea(1), new { variantId = water, quantity = 2 });
        var tab = Assert.Single(await TabsAsync());
        Assert.Equal(("Table 4", 3), (tab.Name, tab.Lines.Count));
        Assert.Equal([35_000m, 30_000m, 10_000m], tab.Lines.Select(l => l.UnitPrice));
        Assert.Equal((0, 5), (await _shop.CountAsync("orders"), await _shop.OnHandAsync(water)));

        // The menu gets more expensive and loses the pearls. What was ordered before stays as it was.
        await _shop.ChangePriceAsync(_tea, 50_000);
        await _shop.Owner.PublishAsync(new Change("productTypes", "tea-none", new { name = "Tea", trackingMode = "None", attributes = Array.Empty<object>() }));
        var quote = (await _shop.PostAsync("/api/counter-sales/quote", new { locationId = _shop.LocationId, tabId = table, lines = All(tab) })).Read<QuoteResponse>();
        Assert.Equal(85_000, quote.Total);

        var id = Guid.NewGuid();
        var paid = await PayAsync(id, table, 85_000, All(tab));
        Assert.True(paid.Status == HttpStatusCode.Created, paid.Body);
        Assert.Equal(HttpStatusCode.OK, (await PayAsync(id, table, 85_000, All(tab))).Status);
        var order = await _shop.GetOrderAsync(id);
        Assert.Equal(("Table 4", "Sugar: Less, Topping: Pearls", "Not too cold"), (order.Table, order.Lines[0].Options, order.Lines[0].Note));
        Assert.Equal((3, 85_000m), (await _shop.OnHandAsync(water), (await _shop.GetShiftAsync()).Cash.Sales));

        // Nobody can pay or order there any more, and the next guests get a tab of their own.
        Assert.Empty(await TabsAsync());
        Assert.Equal("tab_closed", (await PayAsync(Guid.NewGuid(), table, 85_000, All(tab))).ErrorCode);
        Assert.Equal("tab_closed", (await RoundAsync(Guid.NewGuid(), table, "Table 4", Coffee())).ErrorCode);
        await OrderAsync(Guid.NewGuid(), "Table 4", Coffee());

        await _shop.Owner.ConfirmAsync();
        Assert.Equal(0, await _shop.CountAsync("tab_lines", $"note IS NOT NULL AND tab_id = '{table}'"));
        Assert.Equal(HttpStatusCode.OK, (await _shop.PostAsync($"/api/online-orders/{id}/remove-contact", new { })).Status);
        Assert.Equal(("Removed", null), ((await _shop.GetOrderAsync(id)).Table, (await _shop.GetOrderAsync(id)).Lines[0].Note));
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task Guests_can_pay_separately_but_never_twice()
    {
        var table = Guid.NewGuid();
        await OrderAsync(table, "Table 1", Tea(3));
        var tab = Assert.Single(await TabsAsync());
        object Part(decimal quantity) => new { variantId = _tea, quantity, tabLineId = tab.Lines[0].Id };
        Assert.Equal(HttpStatusCode.Created, (await PayAsync(Guid.NewGuid(), table, 30_000, Part(1))).Status);
        Assert.Equal((3m, 2m), (await TabsAsync()).Single().Lines.Select(l => (l.Quantity, l.Open)).Single());
        Assert.Equal("tab_changed", (await PayAsync(Guid.NewGuid(), table, 90_000, Part(3))).ErrorCode);

        // Two counters take the money for the rest in the same moment.
        var replies = await _shop.Database.OverlapAsync($"SELECT 1 FROM tabs WHERE id = '{table}' FOR UPDATE",
            () => PayAsync(Guid.NewGuid(), table, 60_000, Part(2)), () => PayAsync(Guid.NewGuid(), table, 60_000, Part(2)));
        Assert.Single(replies, r => r.Status == HttpStatusCode.Created);
        Assert.Contains(replies.Single(r => r.Status != HttpStatusCode.Created).ErrorCode, new[] { "tab_closed", "tab_changed" });
        Assert.Equal((2, 90_000m), (await _shop.CountAsync("orders"), (await _shop.GetShiftAsync()).Cash.Sales));
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task A_round_counts_once_and_a_table_has_one_tab()
    {
        var (table, round) = (Guid.NewGuid(), Guid.NewGuid());
        var replies = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => RoundAsync(round, table, "Terrace", Tea(1))));
        Assert.All(replies, r => Assert.Equal(HttpStatusCode.NoContent, r.Status));
        Assert.Single((await TabsAsync()).Single().Lines);
        Assert.Equal("request_id_reused", (await RoundAsync(round, table, "Terrace", Tea(2))).ErrorCode);

        // Two waiters open the same table.
        Assert.Equal("tab_name_taken", (await RoundAsync(Guid.NewGuid(), Guid.NewGuid(), " terrace ", Tea(1))).ErrorCode);
        var both = await _shop.Database.OverlapAsync($"SELECT pg_advisory_xact_lock(hashtextextended('tab-names:{_shop.LocationId}', 0))",
            () => RoundAsync(Guid.NewGuid(), Guid.NewGuid(), "Bar", Tea(1)), () => RoundAsync(Guid.NewGuid(), Guid.NewGuid(), "Bar", Tea(1)));
        Assert.Single(both, r => r.Status == HttpStatusCode.NoContent);
        Assert.Equal("tab_name_taken", both.Single(r => r.Status != HttpStatusCode.NoContent).ErrorCode);

        // They sit somewhere else now.
        Assert.Equal("tab_name_taken", (await _shop.PostAsync($"/api/tabs/{table}/name", new { name = "BAR" })).ErrorCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync($"/api/tabs/{table}/name", new { name = "Garden" })).Status);
        Assert.Equal(["Garden", "Bar"], (await TabsAsync()).Select(t => t.Name));
    }

    [Fact]
    public async Task What_comes_off_leaves_a_trace()
    {
        var table = Guid.NewGuid();
        await OrderAsync(table, "Table 2", Tea(2));
        var line = (await TabsAsync()).Single().Lines[0].Id;
        Task<Reply> CancelAsync(decimal quantity, decimal open, string reason = "Too sweet") => _shop.PostAsync($"/api/tabs/{table}/cancel-line", new { lineId = line, quantity, open, reason });
        Assert.Equal(HttpStatusCode.BadRequest, (await CancelAsync(1, 2, " ")).Status);
        Assert.Equal("tab_changed", (await CancelAsync(3, 2)).ErrorCode);
        Assert.Equal(HttpStatusCode.NoContent, (await CancelAsync(1, 2)).Status);
        // The same click again, and somebody with an old screen.
        Assert.Equal("tab_changed", (await CancelAsync(1, 2)).ErrorCode);
        Assert.Equal("tab_changed", (await PayAsync(Guid.NewGuid(), table, 60_000, new { variantId = _tea, quantity = 2, tabLineId = line })).ErrorCode);
        Assert.Equal(HttpStatusCode.NoContent, (await CancelAsync(1, 1)).Status);
        Assert.Empty(await TabsAsync());
        Assert.Equal(2, await _shop.CountAsync("audit_entries", "action = 'tab.line_cancelled' AND summary LIKE '%1 × \"Milk tea, Sugar: Less\" for 30000%Too sweet%'"));
        await _shop.CheckBooksAsync();

        // The page about the account and the message about unusual work count it.
        var me = (await _shop.GetAsync<System.Text.Json.JsonElement>("/api/auth/me")).GetProperty("id").GetGuid();
        var work = await _shop.GetAsync<AccountWorkResponse>($"/api/accounts/{me}/work?days=1");
        Assert.Equal((2, 60_000m), work.Figures.Where(f => f.Name == "Taken off tabs").Select(f => (f.Count, f.Amount)).Single());

        // While the shop is stopped, nobody hides cash this way.
        await OrderAsync(Guid.NewGuid(), "Table 3", Tea(1));
        await _shop.Owner.SendAsync(HttpMethod.Post, "/api/security/stop");
        var open = (await TabsAsync()).Single();
        Assert.Equal(HttpStatusCode.Conflict, (await _shop.PostAsync($"/api/tabs/{open.Id}/cancel-line", new { lineId = open.Lines[0].Id, quantity = 1, open = 1, reason = "Mistake" })).Status);
    }

    /// <summary>"No beer after 22:00" is about ordering. Whoever has the beer must be able to pay for it.</summary>
    [Fact]
    public async Task Rules_that_refuse_count_when_the_table_orders()
    {
        var (table, beer) = (Guid.NewGuid(), await _shop.AddBookAsync(price: 20_000, stock: 9));
        object Beer() => new { variantId = beer, quantity = 1 };
        await _shop.Owner.PublishAsync(new Change("rules", "age", new { name = "Age", then = new { @do = "confirm", text = "Is the guest 18?" } }));
        Assert.Equal("rule_confirmation", (await RoundAsync(Guid.NewGuid(), table, "Table 5", Beer())).ErrorCode);
        var confirmed = await _shop.PostAsync("/api/tabs/rounds", new
        {
            id = Guid.NewGuid(), tabId = table, locationId = _shop.LocationId, name = "Table 5", lines = new[] { Beer() }, confirmedRules = new[] { new { key = "age", text = "Is the guest 18?" } },
        });
        Assert.True(confirmed.Status == HttpStatusCode.NoContent, confirmed.Body);
        await _shop.Owner.PublishAsync(new Change("rules", "age", new { name = "Age", then = new { @do = "refuse", text = "Not now." } }),
            new Change("rules", "ten", new { name = "Ten", then = new { @do = "percent", percent = 10 } }));
        Assert.Equal("rule_refused", (await RoundAsync(Guid.NewGuid(), table, "Table 5", Beer())).ErrorCode);

        var tab = Assert.Single(await TabsAsync());
        var paid = await PayAsync(Guid.NewGuid(), table, 18_000, All(tab));
        Assert.True(paid.Status == HttpStatusCode.Created, paid.Body);
        await _shop.CheckBooksAsync();
    }

    /// <summary>A refused payment changes nothing, and a tab can be paid like any other sale.</summary>
    [Fact]
    public async Task A_payment_that_fails_leaves_the_tab_open()
    {
        var (table, water) = (Guid.NewGuid(), await _shop.AddBookAsync(price: 10_000, stock: 1));
        await OrderAsync(table, "BÀN Đ", new { variantId = water, quantity = 1 }, Tea(1, "topping/pearls"));
        Assert.Equal("tab_name_taken", (await RoundAsync(Guid.NewGuid(), Guid.NewGuid(), "bàn đ".Normalize(System.Text.NormalizationForm.FormD), Tea(1))).ErrorCode);
        await _shop.SellOkAsync(water, total: 10_000);
        var tab = Assert.Single(await TabsAsync());
        Assert.Equal(HttpStatusCode.Conflict, (await PayAsync(Guid.NewGuid(), table, 45_000, All(tab))).Status);
        Assert.Equal([1m, 1m], (await TabsAsync()).Single().Lines.Select(l => l.Open));

        // The type cannot begin to count its products while a table has one.
        var draft = await _shop.Owner.CreateDraftAsync(new Change("productTypes", "tea-none", new { name = "Tea", trackingMode = "Serial", attributes = Array.Empty<object>() }));
        Assert.Contains(draft.Problems, p => p.Message.Contains("has not paid yet", StringComparison.Ordinal));
        // Neither can a location close.
        var garden = await _shop.AddLocationAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync("/api/tabs/rounds", new { id = Guid.NewGuid(), tabId = Guid.NewGuid(), locationId = garden, name = "BÀN Đ", lines = new[] { Tea(1) } })).Status);
        Assert.Contains("have not paid yet", (await _shop.PostAsync($"/api/locations/{garden}/close", new { })).Body);

        await _shop.ReceiveAsync(water, 1, 5_000);
        var id = Guid.NewGuid();
        var paid = await _shop.PostAsync("/api/counter-sales", new
        {
            id, tabId = table, locationId = _shop.LocationId, expectedTotal = 36_000, lines = All(tab), discount = new { percent = "20" }, discountReason = "Regular",
        });
        Assert.True(paid.Status == HttpStatusCode.Created, paid.Body);
        var back = (await _shop.ReturnPartAsync(await _shop.GetOrderAsync(id), 1)).Read<OrderResponse>();
        Assert.Equal(8_000, back.Refunds.Sum(r => r.Amount));
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task Nonsense_is_refused()
    {
        var (table, phone) = (Guid.NewGuid(), await _shop.AddPhoneAsync(10_000, "S-1"));
        Assert.Equal("extras_missing", (await RoundAsync(Guid.NewGuid(), table, "A", new { variantId = _tea, quantity = 1 })).ErrorCode);
        Assert.Equal("tab_needs_serial", (await RoundAsync(Guid.NewGuid(), table, "A", new { variantId = phone, serial = "S-1" })).ErrorCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await RoundAsync(Guid.NewGuid(), table, " ", Tea(1))).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await RoundAsync(Guid.NewGuid(), table, "A")).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await RoundAsync(Guid.NewGuid(), table, "A", new { variantId = _tea, quantity = 1, extras = new[] { "sugar/less" }, discount = new { percent = "100" } })).Status);
        Assert.Equal(0, await _shop.CountAsync("tabs"));

        await OrderAsync(table, "A", Tea(1));
        await OrderAsync(Guid.NewGuid(), "B", Tea(1));
        var (a, b) = ((await TabsAsync())[0].Lines[0].Id, (await TabsAsync())[1].Lines[0].Id);
        object Line(Guid tabLineId, decimal quantity = 1) => new { variantId = _tea, quantity, tabLineId };
        // The line of another table, a line without its table, twice the same line, and in an exchange.
        Assert.Equal("tab_changed", (await PayAsync(Guid.NewGuid(), table, 30_000, Line(b))).ErrorCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PayAsync(Guid.NewGuid(), null, 30_000, Line(a))).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await PayAsync(Guid.NewGuid(), table, 60_000, Line(a), Line(a))).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await PayAsync(Guid.NewGuid(), table, 30_000, Tea(1))).Status);
        var order = await _shop.SellOkAsync(await _shop.AddCoffeeAsync(), total: 30_000);
        Assert.Equal("not_found", (await _shop.PostAsync("/api/exchanges", new
        {
            id = Guid.NewGuid(), orderId = order.Id, returnedLines = new[] { new { orderLineId = order.Lines[0].Id, quantity = 1, condition = "Resellable" } }, lines = new[] { Line(a) }, expectedDifference = 0,
        })).ErrorCode);

        // Somebody at another location neither sees nor changes it.
        var elsewhere = await _shop.AddStaffAsync([Permission.Sell], locationId: await _shop.AddLocationAsync());
        Assert.NotEqual(HttpStatusCode.OK, (await elsewhere.Client.SendAsync(HttpMethod.Get, $"/api/tabs?locationId={_shop.LocationId}")).Status);
        Assert.Equal("not_found", (await elsewhere.Client.SendAsync(HttpMethod.Post, $"/api/tabs/{table}/name", new { name = "Mine" })).ErrorCode);

        // Without the setting, no new round. What is open can still be paid.
        await _shop.SetAsync("uses-tabs", false);
        Assert.Equal("tabs_off", (await RoundAsync(Guid.NewGuid(), table, "A", Tea(1))).ErrorCode);
        Assert.Equal(HttpStatusCode.Created, (await PayAsync(Guid.NewGuid(), table, 30_000, Line(a))).Status);
    }

    private object Tea(decimal quantity, params string[] extras) => new { variantId = _tea, quantity, extras = (string[])["sugar/less", .. extras], note = extras.Length > 0 ? "Not too cold" : null };

    /// <summary>After the menu has changed.</summary>
    private object Coffee() => new { variantId = _tea, quantity = 1 };

    private static object[] All(TabResponse tab) => [.. tab.Lines.Where(l => l.Open > 0).Select(l => new { l.VariantId, quantity = l.Open, tabLineId = l.Id })];

    private Task<List<TabResponse>> TabsAsync() => _shop.GetAsync<List<TabResponse>>($"/api/tabs?locationId={_shop.LocationId}");

    private Task<Reply> RoundAsync(Guid id, Guid tabId, string name, params object[] lines) => _shop.PostAsync("/api/tabs/rounds", new { id, tabId, locationId = _shop.LocationId, name, lines });

    private async Task OrderAsync(Guid tabId, string name, params object[] lines)
    {
        var reply = await RoundAsync(Guid.NewGuid(), tabId, name, lines);
        Assert.True(reply.Status == HttpStatusCode.NoContent, reply.Body);
    }

    private Task<Reply> PayAsync(Guid id, Guid? tabId, decimal expectedTotal, params object[] lines) => _shop.PostAsync("/api/counter-sales", new { id, tabId, locationId = _shop.LocationId, expectedTotal, lines });
}
