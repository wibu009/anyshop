using System.Net;
using AnyShop.Common.Application.Access;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Orders.Application.Making;
using AnyShop.Modules.Orders.Application.Tabs;

namespace AnyShop.IntegrationTests.Orders;

/// <summary>Rule 5.23: whoever makes the drinks sees each one once.</summary>
public sealed class MakingTests : IAsyncLifetime
{
    private Shop _shop = null!;
    private Guid _coffee;
    private Guid _book;

    public async ValueTask InitializeAsync()
    {
        _shop = await Shop.StartAsync();
        _coffee = await _shop.AddCoffeeAsync();
        _book = await _shop.AddBookAsync(stock: 20);
        await _shop.SetAsync("uses-tabs", true);
    }

    public ValueTask DisposeAsync() => _shop.DisposeAsync();

    [Fact]
    public async Task Rounds_and_sales_appear_until_somebody_made_them()
    {
        var (table, first, second) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        await RoundAsync(first, table, 2);
        _shop.Factory.Clock.Skip(TimeSpan.FromMinutes(3));
        var sale = await _shop.SellAsync(Guid.NewGuid(), 110_000, (_coffee, 1), (_book, 1));
        Assert.True(sale.Status == HttpStatusCode.Created, sale.Body);
        // Nobody makes a book.
        await _shop.SellOkAsync(_book);
        await RoundAsync(second, table, 1);

        var list = await ListAsync();
        Assert.Equal(["Table", "Counter", "Table"], list.Select(t => t.Kind));
        Assert.Equal((first, "Table 7", 2m, "Hot"), (list[0].Id, list[0].Name, Assert.Single(list[0].Lines).Quantity, list[0].Lines[0].Note));
        Assert.Equal("Coffee", Assert.Single(list[1].Lines).ProductName);

        // Two people tap at the same time, and a wrong tap comes back.
        var replies = await _shop.Database.OverlapAsync($"SELECT pg_advisory_xact_lock(hashtextextended('made:{first}', 0))", () => MarkAsync(first), () => MarkAsync(first));
        Assert.All(replies, r => Assert.Equal(HttpStatusCode.NoContent, r.Status));
        Assert.Equal([list[1].Id, second], (await ListAsync()).Select(t => t.Id));
        await _shop.PostAsync($"/api/making/{first}/not-made", new { });
        Assert.Equal(3, (await ListAsync()).Count);
        await MarkAsync(first);

        // Paying makes nothing appear again. The guests can pay before the drink is there, and its note stays.
        var tab = (await _shop.GetAsync<List<TabResponse>>($"/api/tabs?locationId={_shop.LocationId}")).Single();
        var paid = await _shop.PostAsync("/api/counter-sales", new
        {
            id = Guid.NewGuid(), tabId = table, locationId = _shop.LocationId, expectedTotal = 90_000, lines = tab.Lines.Select(l => new { l.VariantId, quantity = l.Open, tabLineId = l.Id }),
        });
        Assert.True(paid.Status == HttpStatusCode.Created, paid.Body);
        list = await ListAsync();
        Assert.Equal([sale.Read<AnyShop.Modules.Orders.Application.Orders.GetOrder.OrderResponse>().Id, second], list.Select(t => t.Id));
        Assert.Equal("Hot", list[1].Lines[0].Note);

        // Tomorrow, nobody makes them any more.
        _shop.Factory.Clock.Skip(TimeSpan.FromHours(13));
        var tomorrow = await _shop.Factory.SignInAsync();
        Assert.Empty((await tomorrow.SendAsync(HttpMethod.Get, $"/api/making?locationId={_shop.LocationId}")).Read<List<ToMake>>());
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task What_comes_off_a_tab_leaves_the_list()
    {
        var (table, round) = (Guid.NewGuid(), Guid.NewGuid());
        await RoundAsync(round, table, 2);
        var line = (await _shop.GetAsync<List<TabResponse>>($"/api/tabs?locationId={_shop.LocationId}")).Single().Lines[0].Id;
        Task<Reply> CancelAsync(int open) => _shop.PostAsync($"/api/tabs/{table}/cancel-line", new { lineId = line, quantity = 1, open, reason = "Mistake" });
        Assert.Equal(HttpStatusCode.NoContent, (await CancelAsync(2)).Status);
        Assert.Equal(1, (await ListAsync()).Single().Lines[0].Quantity);
        await CancelAsync(1);
        Assert.Empty(await ListAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await MarkAsync(round)).Status);
    }

    /// <summary>The other tea of the same line is paid and still has to be made without nuts.</summary>
    [Fact]
    public async Task A_note_stays_with_what_still_has_to_be_made()
    {
        var table = Guid.NewGuid();
        await RoundAsync(Guid.NewGuid(), table, 2);
        await RoundAsync(Guid.NewGuid(), table, 1);
        var lines = (await _shop.GetAsync<List<TabResponse>>($"/api/tabs?locationId={_shop.LocationId}")).Single().Lines;
        Task<Reply> PayAsync(Guid id, Guid line) => _shop.PostAsync("/api/counter-sales", new
        {
            id, tabId = table, locationId = _shop.LocationId, expectedTotal = 30_000, lines = new[] { new { variantId = _coffee, quantity = 1, tabLineId = line } },
        });
        var first = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.Created, (await PayAsync(first, lines[0].Id)).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync($"/api/tabs/{table}/cancel-line", new { lineId = lines[0].Id, quantity = 1, open = 1, reason = "Mistake" })).Status);
        Assert.Equal(["Hot", "Hot"], (await ListAsync()).Select(t => Assert.Single(t.Lines).Note));

        // Whoever paid can only be forgotten when nobody needs the notes of the table any more.
        await _shop.Owner.ConfirmAsync();
        Task<Reply> ForgetAsync() => _shop.PostAsync($"/api/online-orders/{first}/remove-contact", new { });
        Assert.Equal("tab_open", (await ForgetAsync()).ErrorCode);
        Assert.Equal(HttpStatusCode.Created, (await PayAsync(Guid.NewGuid(), lines[1].Id)).Status);
        Assert.Equal(HttpStatusCode.OK, (await ForgetAsync()).Status);
        Assert.Equal(0, await _shop.CountAsync("tab_lines", "note IS NOT NULL"));
    }

    [Fact]
    public async Task What_comes_back_before_it_is_made_leaves_the_list()
    {
        var sale = (await _shop.SellAsync(Guid.NewGuid(), 140_000, (_coffee, 2), (_book, 1))).Read<AnyShop.Modules.Orders.Application.Orders.GetOrder.OrderResponse>();
        var coffee = sale.Lines.Single(l => l.VariantId == _coffee).Id;
        Task<Reply> BackAsync() => _shop.PostAsync("/api/returns", new { id = Guid.NewGuid(), orderId = sale.Id, lines = new[] { new { orderLineId = coffee, quantity = 1, condition = "Resellable" } } });
        Assert.Equal(HttpStatusCode.Created, (await BackAsync()).Status);
        Assert.Equal(1, (await ListAsync()).Single().Lines.Single().Quantity);
        await BackAsync();
        Assert.Empty(await ListAsync());
    }

    [Fact]
    public async Task An_online_order_comes_when_it_can_start()
    {
        await _shop.OpenWebShopAsync();
        var direct = await _shop.PlaceOkAsync(30_000, [(_coffee, 1)], delivery: "PickUp");
        var transfer = await _shop.PlaceOkAsync(60_000, [(_coffee, 2)], delivery: "PickUp", payment: "BankTransfer");
        await _shop.PlaceOkAsync(80_000, [(_book, 1)], delivery: "PickUp");
        Assert.Equal([direct.Id], (await ListAsync()).Select(t => t.Id));
        await _shop.RecordTransferAsync(transfer, 60_000);
        Assert.Equal([direct.Id, transfer.Id], (await ListAsync()).Select(t => t.Id));
        await _shop.PostAsync($"/api/online-orders/{direct.Id}/cancel", new { reason = "Test" });
        Assert.Equal([transfer.Id], (await ListAsync()).Select(t => t.Id));
        await MarkAsync(transfer.Id);
        Assert.Empty(await ListAsync());

        // The customer wrote something that not everybody may read.
        var (id, token) = (Guid.NewGuid(), WebShopClient.NewToken());
        var placed = await _shop.Factory.CreateBrowser().SendAsync(HttpMethod.Post, "/api/web-shop/orders", new
        {
            id, delivery = "PickUp", payment = "OnReceipt", trackingToken = token, expectedTotal = 30_000, contact = new { name = "Lan", phone = "0912345678" },
            lines = new[] { new { variantId = _coffee, quantity = 1, note = "Door code 1234" } },
        });
        Assert.True(placed.Status == HttpStatusCode.Created, placed.Body);
        var (bar, packer) = (await _shop.AddStaffAsync([Permission.MakeOrders]), await _shop.AddStaffAsync([Permission.MakeOrders, Permission.ManageOnlineOrders]));
        async Task<ToMakeLine> LineAsync(HttpClient client) => (await client.SendAsync(HttpMethod.Get, $"/api/making?locationId={_shop.LocationId}")).Read<List<ToMake>>().Single().Lines.Single();
        Assert.Equal((null, true), await LineAsync(bar.Client) is var hidden ? (hidden.Note, hidden.HasHiddenNote) : default);
        Assert.Equal(("Door code 1234", false), await LineAsync(packer.Client) is var shown ? (shown.Note, shown.HasHiddenNote) : default);

        // A cake that takes three weeks stays until it is made.
        _shop.Factory.Clock.Skip(TimeSpan.FromDays(20));
        var later = await _shop.Factory.SignInAsync(packer.Account.Email, "my-own-password");
        Assert.Equal([id], (await later.SendAsync(HttpMethod.Get, $"/api/making?locationId={_shop.LocationId}")).Read<List<ToMake>>().Select(t => t.Id));
    }

    [Fact]
    public async Task Somebody_at_the_bar_sees_only_what_to_make()
    {
        var round = Guid.NewGuid();
        await RoundAsync(round, Guid.NewGuid(), 1);
        var (bar, elsewhere, packer) = (await _shop.AddStaffAsync([Permission.MakeOrders]), await _shop.AddStaffAsync([Permission.MakeOrders], locationId: await _shop.AddLocationAsync()),
            await _shop.AddStaffAsync([Permission.ReceiveGoods]));
        Assert.Single((await bar.Client.SendAsync(HttpMethod.Get, $"/api/making?locationId={_shop.LocationId}")).Read<List<ToMake>>());
        Assert.Equal(HttpStatusCode.Forbidden, (await bar.Client.SendAsync(HttpMethod.Get, $"/api/tabs?locationId={_shop.LocationId}")).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await packer.Client.SendAsync(HttpMethod.Get, $"/api/making?locationId={_shop.LocationId}")).Status);
        Assert.NotEqual(HttpStatusCode.OK, (await elsewhere.Client.SendAsync(HttpMethod.Get, $"/api/making?locationId={_shop.LocationId}")).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await elsewhere.Client.SendAsync(HttpMethod.Post, $"/api/making/{round}/made", new { })).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await MarkAsync(Guid.NewGuid())).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await bar.Client.SendAsync(HttpMethod.Post, $"/api/making/{round}/made", new { })).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await elsewhere.Client.SendAsync(HttpMethod.Post, $"/api/making/{round}/not-made", new { })).Status);
        Assert.Empty(await ListAsync());
    }

    private Task<List<ToMake>> ListAsync() => _shop.GetAsync<List<ToMake>>($"/api/making?locationId={_shop.LocationId}");

    private Task<Reply> MarkAsync(Guid id) => _shop.PostAsync($"/api/making/{id}/made", new { });

    private async Task RoundAsync(Guid id, Guid tabId, decimal quantity)
    {
        var reply = await _shop.PostAsync("/api/tabs/rounds", new
        {
            id, tabId, locationId = _shop.LocationId, name = "Table 7", lines = new object[] { new { variantId = _coffee, quantity, note = "Hot" } },
        });
        Assert.True(reply.Status == HttpStatusCode.NoContent, reply.Body);
    }
}
