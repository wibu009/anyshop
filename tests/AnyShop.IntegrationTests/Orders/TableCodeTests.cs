using AnyShop.Modules.Catalog.Application.Products;
using System.Net;
using System.Text.Json;
using AnyShop.Common.Application.Access;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Orders.Application.Online;
using AnyShop.Modules.Orders.Application.Orders.GetOrder;
using AnyShop.Modules.Orders.Application.Tables;
using AnyShop.Modules.Orders.Application.Tabs;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.IntegrationTests.Orders;

/// <summary>Rule 5.24: guests scan the code on their table and ask, and somebody at the counter decides.</summary>
public sealed class TableCodeTests : IAsyncLifetime
{
    private Shop _shop = null!;
    private HttpClient _guest = null!;
    private Guid _tea;
    private TableCodeResponse _code = null!;

    public async ValueTask InitializeAsync()
    {
        _shop = await Shop.StartAsync();
        _tea = await _shop.AddTeaAsync();
        await _shop.SetAsync("uses-tabs", true);
        await _shop.SetAsync("uses-table-codes", true);
        _guest = _shop.Factory.CreateBrowser();
        _code = Assert.Single(await MakeAsync("Table 4"));
    }

    public ValueTask DisposeAsync() => _shop.DisposeAsync();

    [Fact]
    public async Task Guests_ask_and_the_counter_accepts_and_the_table_pays()
    {
        var menu = await MenuAsync();
        var tea = menu.Products.Single(p => p.Name == "Milk tea");
        Assert.Equal(("Table 4", true, 2, 30_000m, false), (menu.Table, tea.TakesNote, tea.Extras.Count, tea.Variants.Single().Price, tea.Variants.Single().IsSoldOut));

        var id = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(id, 70_000, Tea(2, "Not too cold", "topping/pearls"))).Status);
        // Sending it again asks once, and something else needs another ID.
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(id, 70_000, Tea(2, "Not too cold", "topping/pearls"))).Status);
        Assert.Equal("request_id_reused", (await SendAsync(id, 30_000, Tea(1))).ErrorCode);
        Assert.Equal("Waiting", (await AnswerAsync(id))?.Status);
        // Nothing has happened yet.
        Assert.Empty(await TabsAsync());

        var waiting = Assert.Single(await WaitingAsync());
        Assert.Equal((id, "Table 4", "Sugar: Less, Topping: Pearls", "Not too cold", 35_000m, 2m), (waiting.Id, waiting.Table, waiting.Lines[0].Options, waiting.Lines[0].Note, waiting.Lines[0].UnitPrice, waiting.Lines[0].Quantity));
        // The guests saw this price, so it counts.
        await _shop.ChangePriceAsync(_tea, 40_000);
        Assert.Equal(HttpStatusCode.NoContent, (await AcceptAsync(id)).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await AcceptAsync(id)).Status);
        Assert.Equal("already_answered", (await RefuseAsync(id, "No")).ErrorCode);
        Assert.Equal("Accepted", (await AnswerAsync(id))?.Status);
        Assert.Empty(await WaitingAsync());

        // What a waiter writes down is on the same tab.
        var tab = Assert.Single(await TabsAsync());
        Assert.Equal(("Table 4", 35_000m, 2m), (tab.Name, tab.Lines.Single().UnitPrice, tab.Lines.Single().Open));
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(id = Guid.NewGuid(), 40_000, Tea(1))).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await AcceptAsync(id)).Status);
        tab = Assert.Single(await TabsAsync());
        Assert.Equal(2, (await _shop.GetAsync<JsonElement>($"/api/making?locationId={_shop.LocationId}")).GetArrayLength());

        var paid = await _shop.PostAsync("/api/counter-sales", new { id = Guid.NewGuid(), tabId = tab.Id, locationId = _shop.LocationId, expectedTotal = 110_000, lines = tab.Lines.Select(l => new { variantId = l.VariantId, quantity = l.Open, tabLineId = l.Id }) });
        Assert.True(paid.Status == HttpStatusCode.Created, paid.Body);
        Assert.Equal("Not too cold", paid.Read<OrderResponse>().Lines[0].Note);
        // The next guests get a new tab.
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(id = Guid.NewGuid(), 40_000, Tea(1))).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await AcceptAsync(id)).Status);
        Assert.NotEqual(tab.Id, Assert.Single(await TabsAsync()).Id);
        await _shop.CheckBooksAsync();
    }

    /// <summary>Two counters accept two phones of one table at the same moment. The table still has one tab, and nothing is lost.</summary>
    [Fact]
    public async Task Two_counters_at_the_same_time_open_one_tab()
    {
        Guid[] ids = [Guid.NewGuid(), Guid.NewGuid()];
        foreach (var id in ids)
        {
            Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(id, 30_000, Tea(1))).Status);
        }

        var replies = await _shop.Database.OverlapAsync($"SELECT pg_advisory_xact_lock(hashtextextended('tab-names:{_shop.LocationId}', 0))", () => AcceptAsync(ids[0]), () => AcceptAsync(ids[1]));
        foreach (var (index, reply) in replies.Index().Where(r => r.Item.Status != HttpStatusCode.NoContent))
        {
            // The slower one looks again, and then it works.
            Assert.Equal("tab_changed", reply.ErrorCode);
            Assert.Equal(HttpStatusCode.NoContent, (await AcceptAsync(ids[index])).Status);
        }

        Assert.Equal(2, Assert.Single(await TabsAsync()).Lines.Count);

        // The same request twice at once is one round.
        var third = Guid.NewGuid();
        await SendAsync(third, 30_000, Tea(1));
        replies = await _shop.Database.OverlapAsync($"SELECT 1 FROM guest_requests WHERE id = '{third}' FOR UPDATE", () => AcceptAsync(third), () => AcceptAsync(third));
        Assert.All(replies, r => Assert.Equal(HttpStatusCode.NoContent, r.Status));
        Assert.Equal(3, Assert.Single(await TabsAsync()).Lines.Count);
    }

    [Fact]
    public async Task What_guests_send_is_checked()
    {
        var hidden = await _shop.AddIngredientAsync("Milk (ml)");
        var phone = await _shop.AddPhoneAsync(10_000, "S-1");
        var book = await _shop.AddBookAsync(stock: 1);
        Assert.Equal(["Dune", "Milk tea"], (await MenuAsync()).Products.Select(p => p.Name).Order());
        foreach (var (total, line, code) in new (decimal, object, string)[]
        {
            (1, Tea(1), "total_changed"), (30_000, new { variantId = _tea, quantity = 1 }, "extras_missing"), (0, new { variantId = hidden, quantity = 1 }, "off_menu"),
            (10_000, new { variantId = phone, quantity = 1 }, "off_menu"), (0, new { variantId = Guid.NewGuid(), quantity = 1 }, "off_menu"), (160_000, new { variantId = book, quantity = 2 }, "insufficient_stock"),
            (630_000, Tea(21), "validation"), (0, Tea(0), "validation"), (30_000, Tea(1, new string('x', 201)), "validation"),
        })
        {
            var reply = await SendAsync(Guid.NewGuid(), total, line);
            Assert.True(code == "validation" ? reply.Status == HttpStatusCode.BadRequest : reply.ErrorCode == code, $"{code}: {reply.Body}");
        }

        // Phones cannot fill the list of the counter, also not all at once.
        for (var i = 0; i < 6; i++)
        {
            Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(Guid.NewGuid(), 30_000, Tea(1))).Status);
        }

        var replies = await _shop.Database.OverlapAsync($"SELECT pg_advisory_xact_lock(hashtextextended('table-requests:{_code.Path[7..]}', 0))",
            [.. Enumerable.Range(0, 4).Select(_ => (Func<Task<Reply>>)(() => SendAsync(Guid.NewGuid(), 30_000, Tea(1))))]);
        Assert.Equal(2, replies.Count(r => r.Status == HttpStatusCode.NoContent));
        Assert.Equal("table_waits", (await SendAsync(Guid.NewGuid(), 30_000, Tea(1))).ErrorCode);
        var refused = (await WaitingAsync())[0].Id;
        Assert.Equal(HttpStatusCode.BadRequest, (await RefuseAsync(refused, " ")).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await RefuseAsync(refused, "No more ice")).Status);
        Assert.Equal(("Refused", "No more ice"), ((await AnswerAsync(refused))!.Status, (await AnswerAsync(refused))!.Reason));
        Assert.Equal("already_answered", (await AcceptAsync(refused)).ErrorCode);
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(Guid.NewGuid(), 30_000, Tea(1))).Status);
        Assert.Empty(await TabsAsync());
    }

    [Fact]
    public async Task A_code_stops_with_the_table_the_setting_and_the_location()
    {
        // Safe to repeat, and names differ as those of tabs do.
        Assert.Equal(_code.Id, Assert.Single(await MakeAsync(" table 4 ")).Id);
        var other = (await MakeAsync("Table 5")).Single(c => c.Name == "Table 5");
        var id = Guid.NewGuid();
        await SendAsync(id, 30_000, Tea(1));
        // Another table never sees it.
        Assert.Equal("[]", (await _guest.SendAsync(HttpMethod.Get, $"/api/tables/{other.Path[7..]}/requests?id={id}")).Body);

        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync($"/api/table-codes/{_code.Id}/end", new { })).Status);
        // Nobody has to refuse what somebody sent with a misused code.
        Assert.Empty(await WaitingAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await AcceptAsync(id)).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await _guest.SendAsync(HttpMethod.Get, Api(""))).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(Guid.NewGuid(), 30_000, Tea(1))).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await _guest.SendAsync(HttpMethod.Get, "/api/tables/nothing")).Status);
        _code = (await MakeAsync("Table 4")).Single(c => c.Name == "Table 4");
        Assert.Equal("Table 4", (await MenuAsync()).Table);

        var elsewhere = await _shop.AddLocationAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync("/api/table-codes", new { locationId = elsewhere, names = new[] { "Table 4" } })).Status);
        var there = Assert.Single(await _shop.GetAsync<List<TableCodeResponse>>($"/api/table-codes?locationId={elsewhere}"));
        Assert.Equal(HttpStatusCode.OK, (await _guest.SendAsync(HttpMethod.Get, $"/api/tables/{there.Path[7..]}")).Status);
        Assert.True((int)(await _shop.PostAsync($"/api/locations/{elsewhere}/close", new { })).Status < 300);
        Assert.Equal(HttpStatusCode.NotFound, (await _guest.SendAsync(HttpMethod.Get, $"/api/tables/{there.Path[7..]}")).Status);

        await _shop.SetAsync("uses-table-codes", false);
        Assert.Equal(HttpStatusCode.NotFound, (await _guest.SendAsync(HttpMethod.Get, Api(""))).Status);
        Assert.Equal("table_codes_off", (await _shop.PostAsync("/api/table-codes", new { locationId = _shop.LocationId, names = new[] { "9" } })).ErrorCode);
    }

    /// <summary>A request that cannot be accepted now still waits afterwards, so nobody loses it.</summary>
    [Fact]
    public async Task What_stops_an_accept_leaves_the_request_as_it_was()
    {
        var id = Guid.NewGuid();
        await SendAsync(id, 30_000, Tea(1));
        await _shop.SetAsync("uses-tabs", false);
        Assert.Equal("table_codes_off", (await AcceptAsync(id)).ErrorCode);
        await _shop.SetAsync("uses-tabs", true);

        var lines = Enumerable.Range(0, 200).Select(_ => new { variantId = _tea, quantity = 1, extras = new[] { "sugar/less" } });
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync("/api/tabs/rounds", new { id = Guid.NewGuid(), tabId = Guid.NewGuid(), locationId = _shop.LocationId, name = "Table 4", lines })).Status);
        Assert.Equal("tab_too_long", (await AcceptAsync(id)).ErrorCode);
        Assert.Equal("Waiting", (await AnswerAsync(id))?.Status);
        var tab = Assert.Single(await TabsAsync());

        // The table moves while somebody accepts, so the request opens a new tab.
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync($"/api/tabs/{tab.Id}/name", new { name = "Terrace" })).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await AcceptAsync(id)).Status);
        Assert.Equal(["Table 4", "Terrace"], (await TabsAsync()).Select(t => t.Name).Order());
    }

    /// <summary>The menu shows what is left where the guests sit, not where the web shop sells from.</summary>
    [Fact]
    public async Task The_menu_knows_the_stock_of_its_location_and_the_way_to_write_prices()
    {
        var elsewhere = await _shop.AddLocationAsync();
        var book = await _shop.AddBookAsync(stock: 3);
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync("/api/table-codes", new { locationId = elsewhere, names = new[] { "1" } })).Status);
        var here = _code;
        _code = Assert.Single(await _shop.GetAsync<List<TableCodeResponse>>($"/api/table-codes?locationId={elsewhere}"));
        Assert.True((await MenuAsync()).Products.Single(p => p.Name == "Dune").Variants.Single().IsSoldOut);
        Assert.Equal("insufficient_stock", (await SendAsync(Guid.NewGuid(), 80_000, new { variantId = book, quantity = 1 })).ErrorCode);
        _code = here;
        Assert.False((await MenuAsync()).Products.Single(p => p.Name == "Dune").Variants.Single().IsSoldOut);
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(Guid.NewGuid(), 80_000, new { variantId = book, quantity = 1 })).Status);
        await _shop.SetAsync("prices-include-tax", false);
        Assert.False((await MenuAsync()).PricesIncludeTax);

        // Two shelves can have the same name in different places.
        foreach (var (parent, product) in new[] { ("Coffee", "Dune"), ("Tea", "Milk tea") })
        {
            var (above, hot) = (Guid.NewGuid(), Guid.NewGuid());
            await _shop.Owner.SendAsync(HttpMethod.Put, $"/api/categories/{above}", new { name = parent, position = 0 });
            await _shop.Owner.SendAsync(HttpMethod.Put, $"/api/categories/{hot}", new { name = "Hot", parentId = above, position = 0 });
            var id = (await MenuAsync()).Products.Single(p => p.Name == product).Id;
            Assert.Equal(HttpStatusCode.OK, (await _shop.Owner.SendAsync(HttpMethod.Put, $"/api/products/{id}", new { name = product, description = "", isOnline = true, imageIds = Array.Empty<Guid>(), categoryId = hot })).Status);
        }

        Assert.Equal(["Coffee > Hot", "Tea > Hot"], (await MenuAsync()).Products.Select(p => p.Group));
    }

    [Fact]
    public async Task Only_the_counter_of_the_location_answers_and_the_shop_forgets()
    {
        var id = Guid.NewGuid();
        await SendAsync(id, 30_000, Tea(1));
        var elsewhere = await _shop.AddLocationAsync();
        var stranger = await _shop.AddStaffAsync([Permission.Sell], locationId: elsewhere);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.Client.SendAsync(HttpMethod.Post, $"/api/guest-requests/{id}/accept", new { })).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.Client.SendAsync(HttpMethod.Post, $"/api/guest-requests/{id}/refuse", new { reason = "x" })).Status);
        var maker = await _shop.AddStaffAsync([Permission.MakeOrders]);
        Assert.Equal(HttpStatusCode.Forbidden, (await maker.Client.SendAsync(HttpMethod.Get, $"/api/guest-requests?locationId={_shop.LocationId}")).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await maker.Client.SendAsync(HttpMethod.Get, $"/api/table-codes?locationId={_shop.LocationId}")).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _guest.SendAsync(HttpMethod.Post, $"/api/guest-requests/{id}/accept", new { })).Status);

        // A rule that asks for the age asks the person at the counter, not the guest.
        await _shop.Owner.PublishAsync(new Change("rules", "age", JsonSerializer.Deserialize<JsonElement>("""{"name":"Age","then":{"do":"confirm","text":"Is the guest old enough?"}}""")));
        Assert.Equal("Is the guest old enough?", Assert.Single(Assert.Single(await WaitingAsync()).Rules).Text);
        Assert.Equal(HttpStatusCode.Conflict, (await AcceptAsync(id)).Status);
        Assert.Empty(await TabsAsync());
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync($"/api/guest-requests/{id}/accept", new { confirmedRules = new[] { new { key = "age", text = "Is the guest old enough?" } } })).Status);

        _shop.Factory.Clock.Skip(TimeSpan.FromHours(7));
        await using (var scope = _shop.Factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<IOrderWorker>().ForgetGuestRequestsAsync(TestContext.Current.CancellationToken);
        }

        Assert.Equal(0, await _shop.CountAsync("guest_requests"));
        Assert.Single(await TabsAsync());
    }

    /// <summary>What is in a box can be something that guests cannot buy alone (rule 2.17).</summary>
    [Fact]
    public async Task Guests_get_a_box_with_what_is_in_it_now()
    {
        var (cup, spoon) = (await _shop.AddBookAsync(stock: 5), await _shop.AddBookAsync(stock: 5));
        var type = await _shop.AddTypeAsync("gift", new { name = "Gift box", trackingMode = "Bundle", attributes = Array.Empty<object>() });
        var box = (await _shop.PostAsync("/api/products", new { productTypeId = type.Id, name = "Box", sku = "BOX", price = 90_000 })).Read<ProductResponse>().Variants.Single().Id;
        Task<Reply> FillAsync(Guid part) => _shop.Owner.SendAsync(HttpMethod.Put, "/api/recipes", new { variantId = box, items = new[] { new { ingredientId = part, amount = 1 } } });
        Assert.True((await FillAsync(cup)).Status < HttpStatusCode.BadRequest);
        await _shop.Database.ExecuteAsync($"UPDATE products SET is_online = false WHERE id = (SELECT product_id FROM variants WHERE id = '{cup}'); UPDATE products SET is_online = true WHERE name = 'Box'");
        var id = Guid.NewGuid();
        var sent = await SendAsync(id, 90_000, new { variantId = box, quantity = 1 });
        Assert.True(sent.Status == HttpStatusCode.NoContent, sent.Body);
        Assert.Equal(HttpStatusCode.NoContent, (await AcceptAsync(id)).Status);
        Assert.True((await FillAsync(spoon)).Status < HttpStatusCode.BadRequest);
        var tab = Assert.Single(await TabsAsync());
        var paid = await _shop.PostAsync("/api/counter-sales", new { id = Guid.NewGuid(), tabId = tab.Id, locationId = _shop.LocationId, expectedTotal = 90_000, lines = tab.Lines.Select(l => new { variantId = l.VariantId, quantity = l.Open, tabLineId = l.Id }) });
        Assert.True(paid.Status == HttpStatusCode.Created, paid.Body);
        Assert.Equal((4m, 5m), (await _shop.OnHandAsync(cup), await _shop.OnHandAsync(spoon)));
        await _shop.CheckBooksAsync();
    }

    private string Api(string rest) => $"/api/tables/{_code.Path[7..]}{rest}";

    private object Tea(decimal quantity, string? note = null, params string[] extras) => new { variantId = _tea, quantity, note, extras = (string[])["sugar/less", .. extras] };

    private async Task<List<TableCodeResponse>> MakeAsync(string name)
    {
        var made = await _shop.PostAsync("/api/table-codes", new { locationId = _shop.LocationId, names = new[] { name } });
        Assert.True(made.Status == HttpStatusCode.NoContent, made.Body);
        return await _shop.GetAsync<List<TableCodeResponse>>($"/api/table-codes?locationId={_shop.LocationId}");
    }

    private async Task<TableMenuResponse> MenuAsync() => (await _guest.SendAsync(HttpMethod.Get, Api(""))).Read<TableMenuResponse>();

    private Task<Reply> SendAsync(Guid id, decimal expectedTotal, params object[] lines) => _guest.SendAsync(HttpMethod.Post, Api("/requests"), new { id, expectedTotal, lines });

    private async Task<GuestAnswerResponse?> AnswerAsync(Guid id) => (await _guest.SendAsync(HttpMethod.Get, Api($"/requests?id={id}"))).Read<List<GuestAnswerResponse>>().SingleOrDefault();

    private Task<Reply> AcceptAsync(Guid id) => _shop.PostAsync($"/api/guest-requests/{id}/accept", new { });

    private Task<Reply> RefuseAsync(Guid id, string reason) => _shop.PostAsync($"/api/guest-requests/{id}/refuse", new { reason });

    private Task<List<WaitingGuestsResponse>> WaitingAsync() => _shop.GetAsync<List<WaitingGuestsResponse>>($"/api/guest-requests?locationId={_shop.LocationId}");

    private Task<List<TabResponse>> TabsAsync() => _shop.GetAsync<List<TabResponse>>($"/api/tabs?locationId={_shop.LocationId}");
}
