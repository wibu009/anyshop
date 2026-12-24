using System.Net;
using System.Security.Cryptography;
using System.Text;
using AnyShop.Common.Application.Access;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Accounting.Application.Books;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Inventory.Application.Locations.GetLocations;
using AnyShop.Modules.Orders.Application.Online.Courier;
using AnyShop.Modules.Orders.Application.Online.GetDeliveryCash;
using AnyShop.Modules.Orders.Application.Online.GetOnlineOrders;
using AnyShop.Modules.Orders.Application.Online.QuoteCart;
using AnyShop.Modules.Orders.Application.Online.TrackOrder;
using AnyShop.Modules.Orders.Application.Online.WhereIsIt;
using AnyShop.Modules.Orders.Application.Orders.GetOrder;

namespace AnyShop.IntegrationTests.Online;

/// <summary>What a customer can see between ordering and getting the goods, and who else can see it.</summary>
public sealed class DeliveryTrackingTests : IAsyncLifetime
{
    private const string Secret = "a-secret-that-only-both-sides-know";
    private Shop _shop = null!;
    private SoftwareAuthenticator _device = null!;

    public async ValueTask InitializeAsync()
    {
        _shop = await Shop.StartAsync();
        _device = await _shop.OpenWebShopAsync();
    }

    public ValueTask DisposeAsync() => _shop.DisposeAsync();

    [Fact]
    public async Task The_customer_knows_the_day_from_the_beginning_and_hears_about_a_new_one()
    {
        var book = await _shop.AddBookAsync(stock: 9);
        await _shop.SetAsync("web-days-to-prepare", 2);
        await _shop.SetAsync("web-days-on-the-way-from", 1);
        await _shop.SetAsync("web-days-on-the-way-to", 4);
        var today = Today();
        var quote = (await _shop.PostAsync("/api/web-shop/cart", new { lines = new[] { new { variantId = book, quantity = 1 } }, delivery = "Delivery" })).Read<CartResponse>();
        Assert.Equal((today.AddDays(3), today.AddDays(6)), (quote.Arrives.From, quote.Arrives.Until));

        var order = await _shop.PlaceOkAsync(80_000, [(book, 1)]);
        Assert.Equal((today.AddDays(3), today.AddDays(6), false), (await SeeAsync(order)) is { Arrives: { } a, IsLate: var late } ? (a.From, a.Until, late) : default);
        var pickup = await _shop.PlaceOkAsync(80_000, [(book, 1)], delivery: "Pickup");
        Assert.Equal((today.AddDays(2), today.AddDays(2)), (await SeeAsync(pickup)).Arrives is { } p ? (p.From, p.Until) : default);

        // Whoever pays in advance waits from the day of the money.
        var paid = await _shop.PlaceOkAsync(80_000, [(book, 1)], payment: "BankTransfer");
        Assert.Null((await SeeAsync(paid)).Arrives);
        _shop.Factory.Clock.Skip(TimeSpan.FromHours(23));
        var owner = await SignInAsync();
        var transfer = await owner.SendAsync(HttpMethod.Post, "/api/bank-transfers", new { id = Guid.NewGuid(), orderId = paid.Id, amount = 80_000 });
        Assert.True(transfer.Status == HttpStatusCode.OK, transfer.Body);
        Assert.Equal(Today().AddDays(6), (await SeeAsync(paid)).Arrives!.Until);

        // Something goes wrong in the shop.
        Assert.Equal(HttpStatusCode.OK, (await StepAsync(owner, order, "Packed")).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await StepAsync(owner, order, "Delayed")).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await StepAsync(owner, order, "Delayed", arriveUntil: Today().AddDays(-1))).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await StepAsync(owner, order, "Failed")).Status);
        Assert.Equal("not_on_the_way", (await StepAsync(owner, order, "AtPlace", place: "Hanoi")).ErrorCode);
        Assert.Equal(HttpStatusCode.OK, (await StepAsync(owner, order, "Delayed", note: "The road is closed", arriveUntil: Today().AddDays(9))).Status);
        var seen = await SeeAsync(order);
        Assert.Equal((Today().AddDays(9), "Ordered Packed Delayed"), (seen.Arrives!.Until, string.Join(' ', seen.Journey.Select(s => s.Kind))));
        Assert.Equal("The road is closed", seen.Journey[^1].Note);

        // Days pass, and nobody does anything.
        _shop.Factory.Clock.Skip(TimeSpan.FromDays(10));
        owner = await SignInAsync();
        Assert.True((await SeeAsync(order)).IsLate);
        Assert.True((await owner.SendAsync(HttpMethod.Get, "/api/online-orders?open=true")).Read<List<OnlineOrderSummary>>().Single(o => o.Id == order.Id).IsLate);
    }

    [Fact]
    public async Task Sundays_do_not_count_if_nobody_works_then()
    {
        var book = await _shop.AddBookAsync(stock: 9);
        await _shop.SetAsync("web-works-on-sundays", false);
        await _shop.SetAsync("web-days-to-prepare", 6);
        await _shop.SetAsync("web-days-on-the-way-from", 0);
        await _shop.SetAsync("web-days-on-the-way-to", 6);
        var arrives = (await SeeAsync(await _shop.PlaceOkAsync(80_000, [(book, 1)]))).Arrives!;
        // Six working days are exactly a week, wherever it begins, unless it begins on a Sunday.
        var start = Today();
        Assert.Equal(start.DayOfWeek == DayOfWeek.Sunday ? start.AddDays(6) : start.AddDays(7), arrives.From);
        Assert.Equal(arrives.From.AddDays(7), arrives.Until);
    }

    [Fact]
    public async Task Somebody_of_the_shop_brings_it_and_only_this_customer_sees_where_they_are()
    {
        var book = await _shop.AddBookAsync(stock: 9);
        var courier = await _shop.AddStaffAsync([Permission.Deliver]);
        var other = await _shop.AddStaffAsync([Permission.Deliver]);
        var elsewhere = await _shop.AddStaffAsync([Permission.Deliver], locationId: await _shop.AddLocationAsync());
        var (order, stranger) = (await _shop.PlaceOkAsync(80_000, [(book, 1)]), await _shop.PlaceOkAsync(80_000, [(book, 1)]));
        await _shop.Owner.SendAsync(HttpMethod.Put, $"/api/locations/{_shop.LocationId}", new { name = "Main shop", latitude = 21.03, longitude = 105.85 });
        Assert.Equal(21.03, (await _shop.GetAsync<List<LocationResponse>>("/api/locations")).Single(l => l.Id == _shop.LocationId).Latitude);
        Assert.Equal(HttpStatusCode.NoContent, (await AsCustomerAsync("door", new { token = order.Token, latitude = 21.01, longitude = 105.82 })).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await AsCustomerAsync("door", new { token = order.Token, latitude = 121.01, longitude = 105.82 })).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await AsCustomerAsync("door", new { token = WebShopClient.NewToken(), latitude = 21.01, longitude = 105.82 })).Status);

        var couriers = (await _shop.GetAsync<List<Colleague>>($"/api/couriers?locationId={_shop.LocationId}")).Select(c => c.Id).ToList();
        Assert.Contains(courier.Account.Id, couriers);
        Assert.DoesNotContain(elsewhere.Account.Id, couriers);
        var shipment = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(order, Guid.NewGuid(), elsewhere.Account.Id)).Status);
        var sent = await SendAsync(order, shipment, courier.Account.Id);
        Assert.True(sent.Status == HttpStatusCode.OK, sent.Body);
        Assert.Equal(Today(), sent.Read<OrderResponse>().Online!.Arrives!.Until);
        Assert.StartsWith(courier.Account.Name, sent.Read<OrderResponse>().Online!.Shipments[0].Courier!.Name, StringComparison.Ordinal);

        // The address belongs to the work of this person, and of nobody else.
        var mine = Assert.Single(await DeliveriesAsync(courier.Client));
        Assert.Equal(("Lan", "1 Test Street", 21.01, 80_000m, false), (mine.Name, mine.Address, mine.Door!.Latitude, mine.ToCollect, mine.IsSharing));
        Assert.Empty(await DeliveriesAsync(other.Client));
        foreach (var (path, body) in new (string, object)[] { ("start", new { }), ("position", Here), ("stop", new { }), ("report", new { report = "Delivered" }) })
        {
            Assert.Contains((await other.Client.SendAsync(HttpMethod.Post, $"/api/deliveries/{shipment}/{path}", body)).Status, new[] { HttpStatusCode.NotFound, HttpStatusCode.Conflict });
        }

        Assert.Equal((21.03, 21.01, null), await MapAsync(order) is var before ? (before.Shop!.Latitude, before.Door!.Latitude, before.Position) : default);
        await DoAsync("start");
        await DoAsync("start");
        await DoAsync("position", Here);
        await DoAsync("position", new { latitude = 21.02, longitude = 105.84, accuracy = 12.5 });
        Assert.Equal((21.02, 12.5), await MapAsync(order) is { Position: { } now } ? (now.Latitude, now.Accuracy) : default);
        Assert.Null((await MapAsync(stranger)).Position);
        Assert.Equal(HttpStatusCode.NotFound, (await AsCustomerAsync("where", new { token = WebShopClient.NewToken() })).Status);
        Assert.Equal(1, (await SeeAsync(order)).Journey.Count(s => s.Kind == "OutForDelivery"));
        Assert.Equal(21.02, (await _shop.GetAsync<DeliveryMap>($"/api/online-orders/{order.Id}/where")).Position!.Latitude);
        // Only the last position exists anywhere.
        Assert.True(await _shop.CountAsync("temporary_notes", "kind = 'delivery-position'") <= 1);

        // A phone without a connection does not show an old place for long.
        _shop.Factory.Clock.Skip(TimeSpan.FromMinutes(4));
        Assert.Null((await MapAsync(order)).Position);
        await DoAsync("position", Here);
        await DoAsync("report", new { report = "Delivered" });
        Assert.Null((await MapAsync(order)).Position);
        Assert.Equal("not_on_the_way", (await courier.Client.SendAsync(HttpMethod.Post, $"/api/deliveries/{shipment}/position", Here)).ErrorCode);
        Assert.Equal(0, await _shop.CountAsync("temporary_notes", "kind = 'delivery-position'"));
        Assert.Empty(await DeliveriesAsync(courier.Client));
        var seen = await SeeAsync(order);
        Assert.Equal(("Done", null, "Ordered Sent OutForDelivery Delivered"), (seen.Stage, seen.Arrives, string.Join(' ', seen.Journey.Select(s => s.Kind))));

        // The cash comes back to the shop, not to its bank account.
        var owed = Assert.Single(await _shop.GetAsync<List<OwedDeliveryCash>>("/api/delivery-cash"));
        var settlement = new { id = Guid.NewGuid(), paymentIds = new[] { owed.PaymentId }, received = 80_000, cashShiftId = _shop.ShiftId };
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync("/api/delivery-cash/settle", settlement)).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync("/api/delivery-cash/settle", settlement)).Status);
        Assert.Equal((80_000m, 1_080_000m), ((await _shop.GetShiftAsync()).Cash.Added, (await _shop.GetShiftAsync()).Cash.Expected));
        var books = await _shop.GetAsync<BooksResponse>("/api/books?pack=international");
        Assert.Equal(1_080_000, books.Sheets.Single(s => s.Title == "Cash book").Totals[^1].Number);
        Assert.Equal(0, books.Sheets.Single(s => s.Title == "Bank book").Totals.LastOrDefault()?.Number ?? 0);

        // The door on the map is as personal as the address.
        await _shop.Owner.ConfirmAsync(_device);
        Assert.Equal(HttpStatusCode.OK, (await _shop.PostAsync($"/api/online-orders/{order.Id}/remove-contact", new { })).Status);
        Assert.Equal(0, await _shop.CountAsync("order_contacts", $"order_id = '{order.Id}' AND latitude IS NOT NULL"));
        await _shop.CheckBooksAsync();

        async Task DoAsync(string what, object? body = null)
        {
            var reply = await courier.Client.SendAsync(HttpMethod.Post, $"/api/deliveries/{shipment}/{what}", body ?? new { });
            Assert.True(reply.Status == HttpStatusCode.NoContent, reply.Body);
        }
    }

    [Fact]
    public async Task A_carrier_reports_by_itself_and_only_signed_messages_count()
    {
        var book = await _shop.AddBookAsync(stock: 9);
        var carrier = Guid.NewGuid();
        await _shop.Owner.ConfirmAsync(_device);
        Assert.Equal(HttpStatusCode.BadRequest, (await _shop.PostAsync("/api/carriers", new { id = carrier, name = "Fast Post", secret = "short" })).Status);
        var added = await _shop.PostAsync("/api/carriers", new { id = carrier, name = "Fast Post", secret = Secret });
        Assert.True(added.Status == HttpStatusCode.NoContent, added.Body);
        Assert.Equal(0, await _shop.CountAsync("carrier_links", $"secret LIKE '%{Secret}%'"));
        Assert.DoesNotContain("secret", (await _shop.Owner.SendAsync(HttpMethod.Get, "/api/carriers")).Body, StringComparison.OrdinalIgnoreCase);

        var order = await _shop.PlaceOkAsync(80_000, [(book, 1)]);
        await SendAsync(order, Guid.NewGuid(), courierId: null, "Fast Post", "FP1");
        var id = Guid.NewGuid();
        object arrived = new { id, trackingCode = "FP1", step = "AtPlace", place = "Da Nang", arriveUntil = Today().AddDays(5) };
        Assert.Equal(HttpStatusCode.Forbidden, (await NotifyAsync(carrier, arrived, "another-secret-that-is-long-enough")).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await NotifyAsync(carrier, arrived, age: TimeSpan.FromMinutes(11))).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await NotifyAsync(Guid.NewGuid(), arrived)).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await NotifyAsync(carrier, new { id = Guid.NewGuid(), trackingCode = "FP2", step = "AtPlace" })).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await NotifyAsync(carrier, new { id = Guid.NewGuid(), trackingCode = "FP1", step = "Stolen" })).Status);
        var both = await Task.WhenAll(NotifyAsync(carrier, arrived), NotifyAsync(carrier, arrived));
        Assert.All(both, r => Assert.True(r.Status == HttpStatusCode.NoContent, r.Body));
        await NotifyAsync(carrier, new { id = Guid.NewGuid(), trackingCode = "FP1", step = "Failed", note = "Called Mrs Lan twice" });
        await NotifyAsync(carrier, new { id = Guid.NewGuid(), trackingCode = "FP1", step = "TryAgain" });
        var seen = await SeeAsync(order);
        Assert.Equal(("OnTheWay", Today().AddDays(5), "Ordered Sent AtPlace Failed TryAgain"), (seen.Stage, seen.Arrives!.Until, string.Join(' ', seen.Journey.Select(s => s.Kind))));
        Assert.DoesNotContain(seen.Journey, s => s.Note is not null);

        // The customer paid the carrier, who owes it to the shop now, as if a person had reported it.
        var last = new { id = Guid.NewGuid(), trackingCode = "FP1", step = "Delivered" };
        Assert.Equal(HttpStatusCode.NoContent, (await NotifyAsync(carrier, last)).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await NotifyAsync(carrier, last)).Status);
        var done = await _shop.GetOrderAsync(order.Id);
        Assert.Equal(("Completed", "Paid", 80_000m), (done.Status, done.PaymentStatus, Assert.Single(done.Payments).Amount));
        Assert.Equal("conflict", (await NotifyAsync(carrier, new { id = Guid.NewGuid(), trackingCode = "FP1", step = "Failed" })).Status == HttpStatusCode.Conflict ? "conflict" : "");

        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync($"/api/carriers/{carrier}/remove", new { })).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await NotifyAsync(carrier, arrived)).Status);
        await _shop.CheckBooksAsync();
    }

    /// <summary>The session of the start does not last for days.</summary>
    private async Task<HttpClient> SignInAsync()
    {
        var client = _shop.Factory.CreateBrowser();
        await client.SignInAsync(_device);
        return client;
    }

    private static readonly object Here = new { latitude = 21.025, longitude = 105.845, accuracy = 20 };

    private DateOnly Today() => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_shop.Factory.Clock.GetUtcNow(), TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh")).DateTime);

    private Task<Reply> AsCustomerAsync(string what, object body) => _shop.Factory.CreateBrowser().SendAsync(HttpMethod.Post, $"/api/web-shop/orders/{what}", body);

    private async Task<TrackedOrderResponse> SeeAsync(WebOrder order) => (await AsCustomerAsync("track", new { token = order.Token })).Read<TrackedOrderResponse>();

    private async Task<DeliveryMap> MapAsync(WebOrder order) => (await AsCustomerAsync("where", new { token = order.Token })).Read<DeliveryMap>();

    private static async Task<List<MyDelivery>> DeliveriesAsync(HttpClient client) => (await client.SendAsync(HttpMethod.Get, "/api/deliveries")).Read<List<MyDelivery>>();

    private static Task<Reply> StepAsync(HttpClient client, WebOrder order, string kind, string? place = null, string? note = null, DateOnly? arriveUntil = null) =>
        client.SendAsync(HttpMethod.Post, $"/api/online-orders/{order.Id}/steps", new { id = Guid.NewGuid(), kind, place, note, arriveUntil });

    private Task<Reply> SendAsync(WebOrder order, Guid id, Guid? courierId, string? carrier = null, string? trackingCode = null) =>
        _shop.PostAsync("/api/shipments", new { id, orderId = order.Id, courierId, carrier, trackingCode });

    private async Task<Reply> NotifyAsync(Guid carrier, object message, string secret = Secret, TimeSpan age = default)
    {
        var body = System.Text.Json.JsonSerializer.Serialize(message);
        var time = (_shop.Factory.Clock.GetUtcNow() - age).ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture);
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/carriers/{carrier}/notify") { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        request.Headers.Add("X-AnyShop-Time", time);
        request.Headers.Add("X-AnyShop-Signature", Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes($"{time}.{body}"))));
        using var response = await _shop.Factory.CreateBrowser().SendAsync(request, TestContext.Current.CancellationToken);
        return new Reply(response.StatusCode, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }
}
