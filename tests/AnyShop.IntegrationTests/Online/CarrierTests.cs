using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;
using AnyShop.CarrierSimulator;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Outbox;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Orders.Application.Online.Carriers;
using AnyShop.Modules.Orders.Application.Online.Carriers.Bookings;
using AnyShop.Modules.Orders.Application.Online.GetDeliveryCash;
using AnyShop.Modules.Orders.Application.Online.GetOnlineOrders;
using AnyShop.Modules.Orders.Application.Online.QuoteCart;
using AnyShop.Modules.Orders.Application.Orders.GetOrder;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.IntegrationTests.Online;

/// <summary>The shop and the carriers GHN and GHTK, played by a simulator that speaks as their documentation says.</summary>
public sealed class CarrierTests : IAsyncLifetime
{
    private const string Province = "Hồ Chí Minh";
    private const string Ward = "Phường Sài Gòn";
    private CarrierServer _carriers = null!;
    private Shop _shop = null!;
    private Guid _book;

    private Simulator Simulator => _carriers.Simulator;

    public async ValueTask InitializeAsync()
    {
        _carriers = await CarrierServer.StartAsync();
        _shop = await Shop.StartAsync(_carriers.Settings);
        await _shop.OpenWebShopAsync(withBankAccount: false);
        await _shop.SetAsync("web-days-to-prepare", 1);
        _book = await _shop.AddBookAsync(stock: 20);
        await _shop.Owner.ConfirmAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await _shop.DisposeAsync();
        await _carriers.DisposeAsync();
    }

    [Theory]
    [InlineData("ghn", "Token is not valid!")]
    [InlineData("ghtk", "Cần cung cấp token hợp lệ")]
    public async Task Only_the_owner_connects_a_carrier_and_only_with_a_key_that_works(string provider, string refusal)
    {
        var clerk = await _shop.AddStaffAsync([Permission.ManageOnlineOrders]);
        var body = new { id = Guid.NewGuid(), provider, environment = "Practice", token = Simulator.Token, pickUpId = PickUpOf(provider) };
        Assert.Equal(HttpStatusCode.Forbidden, (await clerk.Client.SendAsync(HttpMethod.Post, "/api/carriers/connect", body)).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await clerk.Client.SendAsync(HttpMethod.Post, "/api/carriers/pick-ups", body)).Status);

        var wrong = await _shop.PostAsync("/api/carriers/pick-ups", new { provider, environment = "Practice", token = "wrong" });
        Assert.Equal(HttpStatusCode.BadRequest, wrong.Status);
        Assert.Contains(refusal, wrong.Body, StringComparison.Ordinal);
        // It becomes a header, so it cannot contain another one.
        Assert.Equal(HttpStatusCode.BadRequest, (await _shop.PostAsync("/api/carriers/pick-ups", new { provider, environment = "Practice", token = "a\r\nX-Evil: 1" })).Status);
        Assert.Contains((await _shop.PostAsync("/api/carriers/pick-ups", body)).Read<List<PickUpPlace>>(), p => p.Id == PickUpOf(provider));

        Assert.Equal(HttpStatusCode.BadRequest, (await _shop.PostAsync("/api/carriers/connect", new { id = Guid.NewGuid(), provider, environment = "Practice", token = Simulator.Token, pickUpId = "1" })).Status);
        var connected = await _shop.PostAsync("/api/carriers/connect", body);
        Assert.True(connected.Status == HttpStatusCode.NoContent, connected.Body);
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync("/api/carriers/connect", body)).Status);
        Assert.Equal("carrier_connected", (await _shop.PostAsync("/api/carriers/connect", body with { id = Guid.NewGuid() })).ErrorCode);
        Assert.Equal(0, await _shop.CountAsync("carrier_links", $"secret LIKE '%{Simulator.Token}%'"));
        Assert.Equal(0, await _shop.CountAsync("audit_entries", $"summary LIKE '%{Simulator.Token}%'"));
        var all = await _shop.Owner.SendAsync(HttpMethod.Get, "/api/carriers");
        Assert.DoesNotContain(Simulator.Token, all.Body, StringComparison.Ordinal);
        Assert.Equal((provider, "Practice", true), all.Read<List<CarrierResponse>>().Single() is var c ? (c.Provider, c.Environment, c.IsForCheckout) : default);

        Simulator.IsAway = true;
        Assert.Equal("carrier_silent", (await _shop.PostAsync("/api/carriers/pick-ups", body)).ErrorCode);
    }

    [Fact]
    public async Task Customers_see_and_pay_the_fee_of_the_carrier_and_its_day()
    {
        var without = await QuoteAsync(1, ward: null);
        Assert.Equal((false, false, 0m), (without.AsksForPlace, without.NeedsPlace, without.DeliveryFee));
        await ConnectAsync("ghn");
        await _shop.SetAsync("web-delivery-fee", 15_000);
        var before = await QuoteAsync(1, ward: null);
        Assert.Equal((true, true), (before.AsksForPlace, before.NeedsPlace));

        // Without a weight, a book counts as 300 grams.
        var light = await QuoteAsync(1);
        Assert.Equal((20_900m, "GHN", false, 100_900m), (light.DeliveryFee, light.Carrier, light.NeedsPlace, light.Total));
        Assert.Equal((Today().AddDays(3), Today().AddDays(3)), (light.Arrives.From, light.Arrives.Until));
        var weighed = await _shop.Owner.SendAsync(HttpMethod.Put, $"/api/variants/{_book}/weight", new { weight = 1_000 });
        Assert.True(weighed.Status == HttpStatusCode.OK, weighed.Body);
        Assert.Equal(30_900m, (await QuoteAsync(2)).DeliveryFee);

        // The same question again is not asked again, and an order asks nobody.
        var asked = Simulator.Requests.Count;
        await QuoteAsync(2);
        var order = await PlaceAsync(2, 190_900);
        Assert.Equal(asked, Simulator.Requests.Count);
        Assert.Equal((30_900m, 190_900m), await _shop.GetOrderAsync(order.Id) is var o ? (o.Online!.DeliveryFee, o.Total) : default);
        Assert.Equal(Today().AddDays(3), (await _shop.TrackAsync(order)).Arrives!.Until);

        // The browser cannot choose the fee, and an address that nobody looked at has none.
        Assert.Equal("total_changed", (await _shop.PlaceAsync(NewOrder(2, 160_001))).ErrorCode);
        Assert.Equal("quote_over", (await _shop.PlaceAsync(NewOrder(3, 270_900))).ErrorCode);
        Assert.Contains("contact.ward", (await _shop.PlaceAsync(WebShopClient.NewOrder(190_900, [(_book, 2)]))).Body, StringComparison.Ordinal);
        Assert.Contains("contact.ward", (await _shop.PlaceAsync(NewOrder(2, 190_900, ward: "Phường Not There"))).Body, StringComparison.Ordinal);
        _shop.Factory.Clock.Skip(TimeSpan.FromMinutes(31));
        Assert.Equal("quote_over", (await _shop.PlaceAsync(NewOrder(2, 190_900))).ErrorCode);

        await _shop.SetAsync("web-free-delivery-from", 100_000);
        Assert.Equal(0, (await QuoteAsync(2)).DeliveryFee);
        await _shop.SetAsync("web-free-delivery-from", 0);
        // The shop can take the same from everybody, and still knows the day.
        await _shop.SetAsync("web-carrier-fee", false);
        var fixedFee = await QuoteAsync(2);
        Assert.Equal((15_000m, Today().AddDays(3)), (fixedFee.DeliveryFee, fixedFee.Arrives.Until));
    }

    [Fact]
    public async Task The_cheapest_carrier_that_goes_there_brings_it_and_without_any_the_shop_has_its_own_fee()
    {
        await _shop.SetAsync("web-delivery-fee", 15_000);
        await ConnectAsync("ghn");
        var ghtk = await ConnectAsync("ghtk");
        Assert.Equal("GHN", (await QuoteAsync(1)).Carrier);
        // From five kilograms on, GHTK costs less.
        await _shop.Owner.SendAsync(HttpMethod.Put, $"/api/variants/{_book}/weight", new { weight = 12_000 });
        var heavy = await QuoteAsync(1);
        Assert.Equal(("GHTK", 118_400m), (heavy.Carrier, heavy.DeliveryFee));
        var order = await PlaceAsync(1, 198_400);
        Assert.Equal(ghtk, (await ParcelAsync(order)).Carriers[0].Id);

        Simulator.RefusedWard = Ward;
        var nobody = await QuoteAsync(3);
        Assert.Equal((null, 15_000m, false), (nobody.Carrier, nobody.DeliveryFee, nobody.NeedsPlace));
        Assert.Equal(HttpStatusCode.Created, (await _shop.PlaceAsync(NewOrder(3, 255_000))).Status);
        Simulator.IsAway = true;
        Assert.Equal(15_000m, (await QuoteAsync(4)).DeliveryFee);
    }

    [Theory]
    [InlineData("ghn", "picked", "transporting", "delivery_fail", "delivering", "delivered")]
    [InlineData("ghtk", "3", "10", "9", "4", "5")]
    public async Task The_carrier_says_every_step_and_the_shop_does_nothing_by_hand(string provider, string picked, string moving, string failed, string onTour, string delivered)
    {
        var link = await ConnectAsync(provider);
        var order = await PlaceAsync(1);
        var total = (await _shop.GetOrderAsync(order.Id)).Total;
        var id = await BookAsync(order, link);
        Assert.Equal("Waiting", (await BookingAsync(order)).Status);
        await _shop.RunOutboxAsync();

        var booking = await BookingAsync(order);
        Assert.Equal(("Booked", Simulator.Find(provider).Code, total), (booking.Status, booking.TrackingCode, booking.ToCollect));
        Assert.True(booking.Fee > 20_000);
        Assert.Equal((20, 1), await _shop.StockOfAsync(_book));
        Assert.Equal(total, Simulator.Find(provider).Collects);
        var label = await _shop.Owner.SendAsync(HttpMethod.Get, $"/api/carrier-bookings/{id}/label");
        Assert.True(label.Status == HttpStatusCode.OK && (provider == "ghn" ? label.Body.Contains("printA5?token=", StringComparison.Ordinal) : label.Body.StartsWith("%PDF", StringComparison.Ordinal)), label.Body);

        // Nothing else can happen to the goods now.
        Assert.Equal("carrier_booked", (await _shop.PostAsync($"/api/online-orders/{order.Id}/cancel", new { reason = "Test" })).ErrorCode);
        Assert.Equal("carrier_booked", (await _shop.PostAsync("/api/shipments", new { id = Guid.NewGuid(), orderId = order.Id, carrier = "Somebody" })).ErrorCode);
        Assert.False((await _shop.TrackAsync(order)).CanCancel);
        Assert.Equal("cannot_cancel", (await _shop.Factory.CreateBrowser().SendAsync(HttpMethod.Post, "/api/web-shop/orders/cancel", new { token = order.Token })).ErrorCode);

        // A forged message only makes the shop ask, and the carrier says that nothing happened.
        await NotifyAsync(link, Simulator.Find(provider), says: delivered);
        Assert.Equal("Booked", (await BookingAsync(order)).Status);

        await MoveAsync(provider, link, picked);
        Assert.Equal((19, 0), await _shop.StockOfAsync(_book));
        Assert.Equal("OnTheWay", (await _shop.TrackAsync(order)).Stage);
        Assert.Equal("handed_over", (await _shop.PostAsync($"/api/carrier-bookings/{id}/cancel", new { })).ErrorCode);
        await MoveAsync(provider, link, moving);
        await MoveAsync(provider, link, failed);
        Assert.Equal("DeliveryFailed", (await _shop.TrackAsync(order)).Stage);
        await MoveAsync(provider, link, onTour);
        // The same news again is no news.
        await MoveAsync(provider, link, onTour);
        await MoveAsync(provider, link, delivered);
        await MoveAsync(provider, link, delivered);
        var seen = await _shop.TrackAsync(order);
        Assert.Equal($"Ordered Sent {(provider == "ghn" ? "Moving" : "Delayed")} Failed TryAgain OutForDelivery Delivered", string.Join(' ', seen.Journey.Select(s => s.Kind)));
        var done = await _shop.GetOrderAsync(order.Id);
        Assert.Equal(("Completed", "Paid", total), (done.Status, done.PaymentStatus, Assert.Single(done.Payments).Amount));

        // The carrier has the money. When it says that it paid it out, the shop sees that, and a person still counts it.
        var owed = Assert.Single(await _shop.GetAsync<List<OwedDeliveryCash>>("/api/delivery-cash"));
        Assert.Equal((total, null), (owed.Amount, owed.PaidOutAt));
        (Simulator.Find(provider).IsPaidOut, Simulator.Find(provider).Status) = (true, provider == "ghtk" ? "6" : delivered);
        await NotifyAsync(link, Simulator.Find(provider), says: Simulator.Find(provider).Status);
        Assert.NotNull(Assert.Single(await _shop.GetAsync<List<OwedDeliveryCash>>("/api/delivery-cash")).PaidOutAt);
        await _shop.CheckBooksAsync();
    }

    [Theory]
    [InlineData("ghn", "delivered")]
    [InlineData("ghtk", "5")]
    public async Task Without_any_message_the_shop_asks_by_itself(string provider, string delivered)
    {
        var order = await PlaceAsync(1, link: await ConnectAsync(provider));
        await BookAsync(order, (await ParcelAsync(order)).Carriers[0].Id);
        await _shop.RunOutboxAsync();
        // Everything between was missed. The goods still leave the stock once, and the money is owed once.
        Simulator.Find(provider).Status = delivered;
        _shop.Factory.Clock.Skip(TimeSpan.FromMinutes(21));
        await _shop.RunOutboxAsync();
        Assert.Equal("Completed", (await _shop.GetOrderAsync(order.Id)).Status);
        Assert.Equal((19, 0), await _shop.StockOfAsync(_book));
        await _shop.CheckBooksAsync();
    }

    [Theory]
    [InlineData("ghn", "picked", "cancel")]
    [InlineData("ghtk", "3", "-1")]
    public async Task A_lost_answer_never_makes_a_second_parcel_and_a_pick_up_can_be_stopped(string provider, string picked, string cancelled)
    {
        var link = await ConnectAsync(provider);
        var order = await PlaceAsync(1);
        Simulator.LosesNextAnswer = true;
        var id = await BookAsync(order, link);
        await _shop.RunOutboxAsync();
        Assert.Equal("Waiting", (await BookingAsync(order)).Status);
        // Somebody stops it before the shop knows whether the carrier got it.
        Assert.Equal(HttpStatusCode.OK, (await _shop.PostAsync($"/api/carrier-bookings/{id}/cancel", new { })).Status);
        Assert.Equal("Cancelling", (await BookingAsync(order)).Status);
        await _shop.RunOutboxAsync();
        Assert.Equal(("Cancelled", cancelled), ((await BookingAsync(order)).Status, Simulator.Find(provider).Status));
        Assert.Equal((20, 1), await _shop.StockOfAsync(_book));

        // Again, and now the answer comes at the second try.
        Simulator.LosesNextAnswer = true;
        var second = await BookAsync(order, link);
        await _shop.RunOutboxAsync();
        _shop.Factory.Clock.Skip(TimeSpan.FromMinutes(1));
        await _shop.RunOutboxAsync();
        Assert.Equal("Booked", (await BookingAsync(order)).Status);
        Assert.Equal(2, Simulator.Parcels.Count);

        // The driver was faster.
        Simulator.Find(provider).Status = picked;
        await _shop.PostAsync($"/api/carrier-bookings/{second}/cancel", new { });
        await _shop.RunOutboxAsync();
        _shop.Factory.Clock.Skip(TimeSpan.FromSeconds(2));
        await _shop.RunOutboxAsync();
        Assert.Equal("Gone", (await BookingAsync(order)).Status);
        Assert.Equal((19, 0), await _shop.StockOfAsync(_book));
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task What_the_carrier_refuses_is_free_again_and_says_why()
    {
        var link = await ConnectAsync("ghn");
        var order = await PlaceAsync(1);
        Simulator.RefusedWard = Ward;
        await BookAsync(order, link);
        await _shop.RunOutboxAsync();
        var refused = await BookingAsync(order);
        Assert.Equal("Refused", refused.Status);
        Assert.Contains("route not found", refused.Problem, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, (await _shop.PostAsync($"/api/online-orders/{order.Id}/cancel", new { reason = "Test" })).Status);
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task Goods_that_come_back_wait_for_a_person_who_looks_at_them()
    {
        var link = await ConnectAsync("ghn");
        var order = await PlaceAsync(1);
        await BookAsync(order, link);
        await _shop.RunOutboxAsync();
        await MoveAsync("ghn", link, "returning");
        await MoveAsync("ghn", link, "returned");
        Assert.Equal((19, 0), await _shop.StockOfAsync(_book));
        Assert.True((await _shop.GetAsync<List<OnlineOrderSummary>>("/api/online-orders?open=true")).Single().IsBackFromCarrier);
        var found = await _shop.GetOrderAsync(order.Id);
        var back = await _shop.PostAsync($"/api/shipments/{found.Online!.Shipments.Single().Id}/came-back",
            new { id = Guid.NewGuid(), lines = found.Lines.Select(l => new { orderLineId = l.Id, quantity = l.Quantity, condition = "Resellable" }) });
        Assert.True(back.Status == HttpStatusCode.OK, back.Body);
        Assert.Equal((20, 0), await _shop.StockOfAsync(_book));
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task Of_many_who_decide_at_the_same_moment_only_one_can()
    {
        var link = await ConnectAsync("ghn");
        var order = await PlaceAsync(1);
        var replies = await _shop.Database.OverlapAsync($"SELECT 1 FROM orders WHERE id = '{order.Id}' FOR UPDATE",
            () => _shop.PostAsync("/api/carrier-bookings", Booking(order, link, Guid.NewGuid())),
            () => _shop.PostAsync("/api/carrier-bookings", Booking(order, link, Guid.NewGuid())),
            () => _shop.PostAsync($"/api/online-orders/{order.Id}/cancel", new { reason = "Test" }),
            () => _shop.PostAsync("/api/shipments", new { id = Guid.NewGuid(), orderId = order.Id, carrier = "Somebody" }));
        Assert.Single(replies, r => r.Status == HttpStatusCode.OK);
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task Two_servers_that_ask_at_the_same_moment_write_it_down_once()
    {
        var link = await ConnectAsync("ghn");
        var order = await PlaceAsync(1);
        var id = await BookAsync(order, link);
        await _shop.RunOutboxAsync();
        Simulator.Find("ghn").Status = "delivered";
        await _shop.Database.OverlapAsync($"SELECT 1 FROM orders WHERE id = '{order.Id}' FOR UPDATE", () => HandleAsync(id), () => HandleAsync(id));
        Assert.Equal((19, 0), await _shop.StockOfAsync(_book));
        Assert.Single((await _shop.GetOrderAsync(order.Id)).Payments);
        Assert.Equal(1, await _shop.CountAsync("shipments"));
        Assert.Null((await BookingAsync(order)).Problem);
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task Names_are_written_as_the_carrier_writes_them_and_a_missing_ward_can_be_added_later()
    {
        var link = await ConnectAsync("ghn");
        await _shop.Owner.SendAsync(HttpMethod.Put, $"/api/carriers/{link}/checkout", new { isForCheckout = false });
        // Somebody ordered while the shop did not ask for the ward.
        var order = await _shop.PlaceOkAsync(80_000, [(_book, 1)]);
        Assert.Null((await ParcelAsync(order)).Ward);
        Assert.Equal(HttpStatusCode.BadRequest, (await _shop.PostAsync("/api/carrier-bookings", new { id = Guid.NewGuid(), orderId = order.Id, carrierId = link, weight = 300, length = 20, width = 15, height = 10 })).Status);
        var booked = await _shop.PostAsync("/api/carrier-bookings", new { id = Guid.NewGuid(), orderId = order.Id, carrierId = link, street = "12 Test Street", ward = "Phường Hòa Hưng", province = Province, weight = 25_000, length = 40, width = 30, height = 30, mayOpen = true, note = "Ring twice" });
        Assert.True(booked.Status == HttpStatusCode.OK, booked.Body);
        await _shop.RunOutboxAsync();
        var sent = Simulator.Find("ghn").Request;
        Assert.Equal(("Phường Hoà Hưng", Province, "12 Test Street, Phường Hòa Hưng, Hồ Chí Minh"), ((string)sent["to_ward_name"]!, (string)sent["to_province_name"]!, (string)sent["to_address"]!));
        // Heavy goods need the size of the box, and the shop pays the carrier.
        Assert.Equal((5, 1, 25_000, "CHOXEMHANGKHONGTHU"), ((int)sent["service_type_id"]!, (int)sent["payment_type_id"]!, (int)sent["items"]![0]!["weight"]!, (string)sent["required_note"]!));
        Assert.Equal("12 Test Street, Phường Hòa Hưng, Hồ Chí Minh", (await _shop.GetOrderAsync(order.Id)).Online!.Contact.Address);

        // Whoever packs parcels does not have to see where people live.
        var packer = await _shop.AddStaffAsync([Permission.ManageOnlineOrders]);
        Assert.Null((await packer.Client.SendAsync(HttpMethod.Get, $"/api/online-orders/{order.Id}/parcel")).Read<ParcelResponse>().Street);
    }

    [Fact]
    public async Task Disconnecting_a_carrier_leaves_nobody_waiting()
    {
        var link = await ConnectAsync("ghtk");
        var order = await PlaceAsync(1);
        await BookAsync(order, link);
        await _shop.RunOutboxAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync($"/api/carriers/{link}/remove", new { })).Status);
        await _shop.RunOutboxAsync();
        Assert.Equal("Cancelled", (await BookingAsync(order)).Status);
        Assert.Equal((false, 0m), await QuoteAsync(1, ward: null) is var q ? (q.AsksForPlace, q.DeliveryFee) : default);
        Assert.Equal(HttpStatusCode.OK, (await _shop.PostAsync($"/api/online-orders/{order.Id}/cancel", new { reason = "Test" })).Status);
        await _shop.PostAsync($"/api/online-orders/{order.Id}/remove-contact", new { });
        Assert.Equal(0, await _shop.CountAsync("carrier_bookings", "tracking_code IS NOT NULL OR problem IS NOT NULL"));
        Assert.Equal(0, await _shop.CountAsync("order_contacts", "ward IS NOT NULL OR province IS NOT NULL"));
        await _shop.CheckBooksAsync();
    }

    private static string PickUpOf(string provider) => provider == "ghn" ? Simulator.GhnShop : Simulator.GhtkPickUp;

    private async Task<Guid> ConnectAsync(string provider)
    {
        var id = Guid.NewGuid();
        var reply = await _shop.PostAsync("/api/carriers/connect", new { id, provider, environment = "Practice", token = Simulator.Token, pickUpId = PickUpOf(provider) });
        Assert.True(reply.Status == HttpStatusCode.NoContent, reply.Body);
        return id;
    }

    private async Task<CartResponse> QuoteAsync(int quantity, string? ward = Ward)
    {
        var reply = await _shop.Factory.CreateBrowser().SendAsync(HttpMethod.Post, "/api/web-shop/cart",
            new { lines = new[] { new { variantId = _book, quantity } }, delivery = "Delivery", ward, province = ward is null ? null : Province });
        Assert.True(reply.Status == HttpStatusCode.OK, reply.Body);
        return reply.Read<CartResponse>();
    }

    private WebOrder NewOrder(int quantity, decimal total, string ward = Ward) =>
        WebShopClient.NewOrder(total, [(_book, quantity)], contact: new { name = "Lan", phone = $"09{Random.Shared.Next(10_000_000, 99_999_999)}", address = "1 Test Street", ward, province = Province });

    private async Task<WebOrder> PlaceAsync(int quantity, decimal? total = null, Guid? link = null)
    {
        var order = NewOrder(quantity, total ?? (await QuoteAsync(quantity)).Total);
        var reply = await _shop.PlaceAsync(order);
        Assert.True(reply.Status == HttpStatusCode.Created, reply.Body);
        return order;
    }

    private Task<ParcelResponse> ParcelAsync(WebOrder order) => _shop.GetAsync<ParcelResponse>($"/api/online-orders/{order.Id}/parcel");

    private static object Booking(WebOrder order, Guid link, Guid id) => new { id, orderId = order.Id, carrierId = link, weight = 300, length = 20, width = 15, height = 10 };

    private async Task<Guid> BookAsync(WebOrder order, Guid link)
    {
        var id = Guid.NewGuid();
        foreach (var _ in new[] { 1, 2 })
        {
            // The second one is a repeated request, and changes nothing.
            var reply = await _shop.PostAsync("/api/carrier-bookings", Booking(order, link, id));
            Assert.True(reply.Status == HttpStatusCode.OK, reply.Body);
        }

        return id;
    }

    private async Task<BookingResponse> BookingAsync(WebOrder order) => (await _shop.GetOrderAsync(order.Id)).Online!.Bookings[^1];

    private async Task MoveAsync(string provider, Guid link, string status)
    {
        Simulator.Find(provider).Status = status;
        await NotifyAsync(link, Simulator.Find(provider), status);
    }

    /// <summary>The message of the carrier arrives, whatever is true, and the shop works on it.</summary>
    private async Task NotifyAsync(Guid link, SimulatedParcel parcel, string says)
    {
        var (type, body) = Simulator.Notify(new SimulatedParcel { Carrier = parcel.Carrier, Code = parcel.Code, Reference = parcel.Reference, Request = new JsonObject(), Status = says });
        var content = new StringContent(body, Encoding.UTF8);
        content.Headers.ContentType = new MediaTypeHeaderValue(type);
        var reply = await _shop.Factory.CreateBrowser().PostAsync($"/api/carriers/{link}/events", content);
        Assert.Equal(HttpStatusCode.OK, reply.StatusCode);
        await _shop.RunOutboxAsync();
    }

    private async Task<bool> HandleAsync(Guid bookingId)
    {
        await using var scope = _shop.Factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetServices<IOutboxHandler>().Single(h => h.Kind == "carrier-booking").HandleAsync(bookingId, 1, CancellationToken.None);
        return true;
    }

    private DateOnly Today() => DateOnly.FromDateTime(_shop.Factory.Clock.GetUtcNow().ToOffset(TimeSpan.FromHours(7)).DateTime);
}
