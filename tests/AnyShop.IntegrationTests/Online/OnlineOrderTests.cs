using System.Net;
using System.Text.Json.Nodes;
using AnyShop.Common.Application.Access;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.IntegrationTests.Identity;
using AnyShop.Modules.Orders.Application.Online.GetDeliveryCash;
using AnyShop.Modules.Orders.Application.Online.GetOnlineOrders;
using AnyShop.Modules.Orders.Application.Orders.GetOrder;
using static AnyShop.IntegrationTests.Abstractions.WebShopClient;

namespace AnyShop.IntegrationTests.Online;

/// <summary>Paying, delivering, cancelling and giving money back (rules 5.2 to 5.5, 6.3 to 6.8 and 10.1).</summary>
public sealed class OnlineOrderTests : IAsyncLifetime
{
    private Shop _shop = null!;
    private SoftwareAuthenticator _device = null!;

    public async ValueTask InitializeAsync()
    {
        _shop = await Shop.StartAsync();
        _device = await _shop.OpenWebShopAsync();
    }

    public ValueTask DisposeAsync() => _shop.DisposeAsync();

    [Fact]
    public async Task Cash_on_delivery_is_paid_when_the_goods_arrive_and_the_carrier_owes_it_until_it_pays_out()
    {
        await _shop.SetAsync("web-delivery-fee", 30_000);
        await _shop.SetAsync("return-days", 7);
        var book = await _shop.AddBookAsync(stock: 5);
        var order = await _shop.PlaceOkAsync(110_000, [(book, 1)]);
        var placed = await _shop.TrackAsync(order);
        Assert.Equal(("Preparing", 80_000m, 30_000m, 110_000m, true), (placed.Stage, placed.GoodsTotal, placed.DeliveryFee, placed.AmountDue, placed.CanCancel));
        Assert.StartsWith("W-", placed.Number);

        var shipment = await _shop.SendAsync(order);
        var sent = await _shop.GetOrderAsync(order);
        Assert.Equal(("Confirmed", "Unpaid", "Fulfilled", true), (sent.Status, sent.PaymentStatus, sent.FulfillmentStatus, sent.Online!.IsOnTheWay));
        Assert.Equal("OnTheWay", (await _shop.TrackAsync(order)).Stage);
        Assert.Equal("on_the_way", (await _shop.ReturnAsync(Guid.NewGuid(), sent)).ErrorCode);
        Assert.Equal("handed_over", (await CancelAsync(order)).ErrorCode);

        await LaterAsync(TimeSpan.FromDays(2));
        await _shop.ReportAsync(shipment, "Delivered");
        Assert.Equal(HttpStatusCode.OK, (await _shop.ReportAsync(shipment, "Delivered")).Status);
        var done = await _shop.GetOrderAsync(order);
        Assert.Equal(("Completed", "Paid"), (done.Status, done.PaymentStatus));
        Assert.Equal(("CashOnDelivery", 110_000m), (Assert.Single(done.Payments).Method, done.Payments[0].Amount));
        // The days to return count from when the customer has the goods.
        Assert.Equal(7, (done.ReturnableUntil!.Value - _shop.Factory.Clock.GetUtcNow()).TotalDays, 0.01);

        var owed = Assert.Single(await _shop.GetAsync<List<OwedDeliveryCash>>("/api/delivery-cash"));
        Assert.Equal((110_000m, "Fast Post", done.Number), (owed.Amount, owed.Carrier, owed.Number));
        var settlement = new { id = Guid.NewGuid(), paymentIds = new[] { owed.PaymentId }, received = 100_000, note = "Fee 10000" };
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync("/api/delivery-cash/settle", settlement)).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync("/api/delivery-cash/settle", settlement)).Status);
        Assert.Equal("already_settled", (await _shop.PostAsync("/api/delivery-cash/settle", settlement with { id = Guid.NewGuid() })).ErrorCode);
        Assert.Empty(await _shop.GetAsync<List<OwedDeliveryCash>>("/api/delivery-cash"));

        // Cash on delivery never went through a drawer.
        Assert.Equal(1_000_000, (await _shop.GetShiftAsync()).Cash.Expected);
        await _shop.CheckBooksAsync();
    }

    /// <summary>The acceptance check of milestone 5: stock comes back only when the goods do.</summary>
    [Fact]
    public async Task A_failed_delivery_returns_stock_only_after_the_goods_arrive()
    {
        var book = await _shop.AddBookAsync(stock: 5);
        var order = await _shop.PlaceOkAsync(240_000, [(book, 3)]);
        var shipment = await _shop.SendAsync(order);
        var lineId = (await _shop.GetOrderAsync(order)).Lines.Single().Id;
        Task<Reply> ComeBackAsync(Guid id, params (decimal Quantity, string Condition)[] parts) => _shop.PostAsync($"/api/shipments/{shipment}/came-back",
            new { id, lines = parts.Select(p => new { orderLineId = lineId, p.Quantity, p.Condition }) });

        Assert.Equal("not_on_the_way", (await ComeBackAsync(Guid.NewGuid(), (3, "Resellable"))).ErrorCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _shop.ReportAsync(shipment, "Failed")).Status);
        await _shop.ReportAsync(shipment, "Failed", "Nobody at home");
        Assert.Equal((2, 0), await _shop.StockOfAsync(book));
        Assert.Equal("DeliveryFailed", (await _shop.TrackAsync(order)).Stage);

        await _shop.ReportAsync(shipment, "TryAgain");
        await _shop.ReportAsync(shipment, "Failed", "Refused");
        Assert.Equal((2, 0), await _shop.StockOfAsync(book));

        Assert.Equal(HttpStatusCode.BadRequest, (await ComeBackAsync(Guid.NewGuid(), (2, "Resellable"))).Status);
        var id = Guid.NewGuid();
        var back = (await ComeBackAsync(id, (2, "Resellable"), (1, "Damaged"))).Read<OrderResponse>();
        Assert.Equal(("Cancelled", "Unpaid", "Unfulfilled"), (back.Status, back.PaymentStatus, back.FulfillmentStatus));
        Assert.Equal((4, 0), await _shop.StockOfAsync(book));
        Assert.Equal(HttpStatusCode.OK, (await ComeBackAsync(id, (2, "Resellable"), (1, "Damaged"))).Status);
        Assert.Equal("not_on_the_way", (await ComeBackAsync(Guid.NewGuid(), (3, "Resellable"))).ErrorCode);
        Assert.Equal("not_on_the_way", (await _shop.ReportAsync(shipment, "Delivered")).ErrorCode);
        Assert.Equal((4, 0), await _shop.StockOfAsync(book));
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task Reports_about_one_shipment_at_the_same_moment_count_once()
    {
        var order = await _shop.PlaceOkAsync(80_000, [(await _shop.AddBookAsync(stock: 1), 1)]);
        var shipment = await _shop.SendAsync(order);
        await _shop.Database.OverlapAsync($"SELECT 1 FROM orders WHERE id = '{order.Id}' FOR UPDATE",
            () => _shop.ReportAsync(shipment, "Delivered"), () => _shop.ReportAsync(shipment, "Failed", "Not there"));
        var after = await _shop.GetOrderAsync(order);
        Assert.Equal((after.Payments.Count == 1, true), (after.Status == "Completed", after.Payments.Count <= 1));
    }

    [Fact]
    public async Task A_transfer_in_advance_is_paid_before_the_goods_leave()
    {
        var order = await _shop.PlaceOkAsync(80_000, [(await _shop.AddBookAsync(stock: 1), 1)], payment: "BankTransfer");
        var waiting = await _shop.TrackAsync(order);
        Assert.Equal(("WaitingForPayment", "0011012345678", 80_000m), (waiting.Stage, waiting.Transfer!.AccountNumber, waiting.Transfer.Amount));
        Assert.Contains("5303704540580000", waiting.Transfer.QrText);
        Assert.Equal(24, (waiting.PayBefore!.Value - _shop.Factory.Clock.GetUtcNow()).TotalHours, 0.1);
        var tooEarly = await _shop.PostAsync("/api/shipments", new { id = Guid.NewGuid(), orderId = order.Id, carrier = "Fast Post" });
        Assert.Equal("not_paid", tooEarly.ErrorCode);

        var transfer = Guid.NewGuid();
        await _shop.RecordTransferAsync(order, 50_000, transfer, "FT1");
        await _shop.RecordTransferAsync(order, 50_000, transfer, "FT1");
        Assert.Equal("request_id_reused", (await _shop.RecordTransferAsync(order, 30_000, transfer, "FT1")).ErrorCode);
        var partly = await _shop.GetOrderAsync(order);
        Assert.Equal(("PartiallyPaid", 30_000m), (partly.PaymentStatus, partly.Online!.Due));

        // Money arrived, so the order does not vanish by itself any more.
        await LaterAsync(TimeSpan.FromDays(3));
        await _shop.ExpireOrdersAsync();
        await _shop.RecordTransferAsync(order, 45_000);
        var paid = await _shop.GetOrderAsync(order);
        Assert.Equal(("Confirmed", "Paid", 15_000m), (paid.Status, paid.PaymentStatus, paid.Online!.Owed));
        await _shop.ReportAsync(await _shop.SendAsync(order), "Delivered");
        Assert.Equal("Completed", (await _shop.GetOrderAsync(order)).Status);
        Assert.Empty(await _shop.GetAsync<List<OwedDeliveryCash>>("/api/delivery-cash"));
    }

    [Fact]
    public async Task An_unpaid_order_expires_and_releases_its_goods_and_late_money_is_not_lost()
    {
        var book = await _shop.AddBookAsync(stock: 2);
        var (late, onReceipt) = (await _shop.PlaceOkAsync(80_000, [(book, 1)], payment: "BankTransfer"), await _shop.PlaceOkAsync(80_000, [(book, 1)]));
        await _shop.ExpireOrdersAsync();
        Assert.Equal((2, 2), await _shop.StockOfAsync(book));
        await LaterAsync(TimeSpan.FromHours(25));
        await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => Task.Run(_shop.ExpireOrdersAsync)));
        Assert.Equal((2, 1), await _shop.StockOfAsync(book));
        Assert.Equal(("Cancelled", "Confirmed"), ((await _shop.GetOrderAsync(late)).Status, (await _shop.GetOrderAsync(onReceipt)).Status));

        await _shop.RecordTransferAsync(late, 80_000);
        var order = await _shop.GetOrderAsync(late);
        Assert.Equal(("Cancelled", 80_000m), (order.Status, order.Online!.Owed));
    }

    /// <summary>Edge case 10: whoever comes first wins, and the money is on the books either way.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Money_that_arrives_at_the_moment_an_order_expires_is_recorded_once(bool isMoneyFirst)
    {
        var book = await _shop.AddBookAsync(stock: 1);
        var order = await _shop.PlaceOkAsync(80_000, [(book, 1)], payment: "BankTransfer");
        await LaterAsync(TimeSpan.FromHours(25));
        Func<Task<bool>>[] both =
        [
            async () => { await _shop.ExpireOrdersAsync(); return true; },
            async () => (await _shop.RecordTransferAsync(order, 80_000)).Status == HttpStatusCode.OK,
        ];
        await _shop.Database.OverlapInOrderAsync($"SELECT 1 FROM orders WHERE id = '{order.Id}' FOR UPDATE", isMoneyFirst ? [both[1], both[0]] : both);
        var after = await _shop.GetOrderAsync(order);
        Assert.Equal(isMoneyFirst ? "Confirmed" : "Cancelled", after.Status);
        Assert.Equal(80_000, Assert.Single(after.Payments).Amount);
        Assert.Equal(after.Status == "Cancelled" ? (80_000m, 0m) : (0m, 1m), (after.Online!.Owed, (await _shop.StockOfAsync(book)).Reserved));
    }

    [Fact]
    public async Task Picking_up_pays_the_rest_into_the_drawer()
    {
        await _shop.SetAsync("web-delivery-fee", 30_000);
        var order = await _shop.PlaceOkAsync(80_000, [(await _shop.AddBookAsync(stock: 1), 1)], delivery: "Pickup");
        Task<Reply> HandOverAsync(decimal amount) =>
            _shop.PostAsync($"/api/online-orders/{order.Id}/hand-over", new { expectedAmount = amount, cashReceived = 100_000 });
        Assert.Equal("for_pickup", (await _shop.PostAsync("/api/shipments", new { id = Guid.NewGuid(), orderId = order.Id, carrier = "X" })).ErrorCode);
        Assert.Equal("not_handed_over", (await _shop.ReturnAsync(Guid.NewGuid(), await _shop.GetOrderAsync(order))).ErrorCode);
        Assert.Equal("total_changed", (await HandOverAsync(70_000)).ErrorCode);

        var done = (await HandOverAsync(80_000)).Read<OrderResponse>();
        Assert.Equal(("Completed", "Paid", "Cash", 20_000m), (done.Status, done.PaymentStatus, done.Payments[0].Method, done.Payments[0].Change));
        // The answer got lost, so the cashier clicks again. That changes nothing.
        Assert.Equal("Completed", (await HandOverAsync(80_000)).Read<OrderResponse>().Status);
        Assert.Equal("Completed", (await HandOverAsync(0)).Read<OrderResponse>().Status);
        Assert.Equal(1_080_000, (await _shop.GetShiftAsync()).Cash.Expected);

        // From here on it is like any other sale.
        Assert.Equal(HttpStatusCode.Created, (await _shop.ReturnAsync(Guid.NewGuid(), done)).Status);
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task Money_goes_back_to_a_bank_account_only_when_a_second_person_agrees()
    {
        var order = await _shop.PlaceOkAsync(80_000, [(await _shop.AddBookAsync(stock: 1), 1)], payment: "BankTransfer");
        await _shop.RecordTransferAsync(order, 80_000);
        await CancelAsync(order);
        var clerk = await _shop.AddStaffAsync([Permission.ConfirmPayments, Permission.ApproveRefunds]);
        var boss = await _shop.AddStaffAsync([Permission.ApproveRefunds], maxRefund: 50_000);
        async Task<(Reply Reply, Guid Id)> RequestAsync(decimal amount)
        {
            var id = Guid.NewGuid();
            return (await clerk.Client.SendAsync(HttpMethod.Post, "/api/refund-requests", new { id, orderId = order.Id, amount, destination = "123 at Bank" }), id);
        }

        Task<Reply> ApproveAsync(HttpClient who, Guid id) => who.SendAsync(HttpMethod.Post, $"/api/refund-requests/{id}/approve");
        Assert.Equal("refund_too_large", (await RequestAsync(80_001)).Reply.ErrorCode);
        var (first, second) = ((await RequestAsync(60_000)).Id, (await RequestAsync(20_000)).Id);
        Assert.Equal("refund_too_large", (await RequestAsync(1)).Reply.ErrorCode);
        Assert.Contains((await _shop.GetAsync<List<OnlineOrderSummary>>("/api/online-orders?open=true")), o => o.Id == order.Id && o.IsRefundWaiting);

        Assert.Equal(HttpStatusCode.Forbidden, (await ApproveAsync(clerk.Client, first)).Status);
        Assert.Equal("refund_over_limit", (await ApproveAsync(boss.Client, first)).ErrorCode);
        Assert.Equal("PartiallyRefunded", (await ApproveAsync(_shop.Owner, first)).Read<OrderResponse>().PaymentStatus);
        Assert.Equal("refund_decided", (await ApproveAsync(_shop.Owner, first)).ErrorCode);
        await _shop.Owner.SendAsync(HttpMethod.Post, $"/api/refund-requests/{second}/reject");

        // Not even the owner with a fresh passkey, as long as somebody else can look at it.
        var own = Guid.NewGuid();
        await _shop.PostAsync("/api/refund-requests", new { id = own, orderId = order.Id, amount = 20_000, destination = "123 at Bank" });
        await _shop.Owner.ConfirmAsync(_device);
        Assert.Equal(HttpStatusCode.Forbidden, (await ApproveAsync(_shop.Owner, own)).Status);
        await _shop.Owner.SendAsync(HttpMethod.Post, $"/api/refund-requests/{own}/reject");
        var after = await _shop.GetOrderAsync(order);
        Assert.Equal((20_000m, 60_000m, "BankTransfer"), (after.Online!.Owed, Assert.Single(after.Refunds).Amount, after.Refunds[0].Method));
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task Someone_alone_in_the_shop_approves_with_a_fresh_passkey_and_the_daily_limit_counts()
    {
        var order = await _shop.PlaceOkAsync(80_000, [(await _shop.AddBookAsync(stock: 1), 1)], payment: "BankTransfer");
        await _shop.RecordTransferAsync(order, 80_000);
        await CancelAsync(order);
        await _shop.Owner.ConfirmAsync(_device);
        await _shop.Owner.SetRefundLimitAsync(70_000);
        async Task<Guid> RequestAsync(decimal amount)
        {
            var id = Guid.NewGuid();
            await _shop.PostAsync("/api/refund-requests", new { id, orderId = order.Id, amount, destination = "123 at Bank" });
            return id;
        }

        var (big, small) = (await RequestAsync(75_000), await RequestAsync(5_000));
        Task<Reply> ApproveAsync(Guid id) => _shop.Owner.SendAsync(HttpMethod.Post, $"/api/refund-requests/{id}/approve");
        Assert.Equal("daily_refund_limit", (await ApproveAsync(big)).ErrorCode);
        _shop.Factory.Clock.Skip(Confirmation.Lifetime);
        Assert.Equal("confirmation_needed", (await ApproveAsync(small)).ErrorCode);
        await _shop.Owner.ConfirmAsync(_device);
        Assert.Equal(HttpStatusCode.OK, (await ApproveAsync(small)).Status);
    }

    [Fact]
    public async Task Returned_goods_can_be_paid_back_later_by_transfer()
    {
        var order = await _shop.PlaceOkAsync(160_000, [(await _shop.AddBookAsync(stock: 2), 2)], payment: "BankTransfer");
        await _shop.RecordTransferAsync(order, 160_000);
        await _shop.ReportAsync(await _shop.SendAsync(order), "Delivered");
        var line = (await _shop.GetOrderAsync(order)).Lines.Single();
        var reply = await _shop.PostAsync("/api/returns", new
        {
            id = Guid.NewGuid(), orderId = order.Id, refundLater = true, lines = new[] { new { orderLineId = line.Id, quantity = 1, condition = "Resellable" } },
        });
        Assert.True(reply.Status == HttpStatusCode.Created, reply.Body);
        Assert.Equal((80_000m, "Paid"), (reply.Read<OrderResponse>().Online!.Owed, reply.Read<OrderResponse>().PaymentStatus));
        var sale = await _shop.SellOkAsync(await _shop.AddBookAsync(stock: 1));
        Assert.Equal("not_online", (await _shop.PostAsync("/api/returns", new
        {
            id = Guid.NewGuid(), orderId = sale.Id, refundLater = true,
            lines = new[] { new { orderLineId = sale.Lines[0].Id, quantity = 1, condition = "Resellable" } },
        })).ErrorCode);
    }

    [Fact]
    public async Task Sending_an_order_twice_makes_one_order_and_the_link_stays_the_same()
    {
        var book = await _shop.AddBookAsync(stock: 5);
        var order = NewOrder(80_000, [(book, 1)], phone: "0912345678");
        var replies = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(() => _shop.PlaceAsync(order))));
        Assert.Equal((1, 3), (replies.Count(r => r.Status == HttpStatusCode.Created), replies.Count(r => r.Status == HttpStatusCode.OK)));
        Assert.Equal((5, 1), await _shop.StockOfAsync(book));
        Assert.Equal("request_id_reused", (await _shop.PlaceAsync(NewOrder(160_000, [(book, 2)], id: order.Id))).ErrorCode);
        Assert.Equal("total_changed", (await _shop.PlaceAsync(NewOrder(1, [(book, 1)]))).ErrorCode);
        Assert.Equal(1, await _shop.CountAsync("orders", $"channel = 'Online'"));
    }

    [Fact]
    public async Task Only_the_link_or_number_and_phone_open_an_order_and_they_show_no_secrets()
    {
        var order = await _shop.PlaceOkAsync(80_000, [(await _shop.AddBookAsync(stock: 1, unitCost: 54_321), 1)], phone: "+84 912 345 678");
        var visitor = _shop.Factory.CreateBrowser();
        Task<Reply> TrackAsync(string? token) => visitor.SendAsync(HttpMethod.Post, "/api/web-shop/orders/track", new { token });
        foreach (var guess in new[] { null, "", "x", order.Id.ToString(), NewToken(), new string('A', 43) })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await TrackAsync(guess)).Status);
        }

        var body = (await TrackAsync(order.Token)).Body;
        foreach (var secret in new[] { "54321", "345 678", "1 Test Street", "Ring twice", order.Id.ToString() })
        {
            Assert.DoesNotContain(secret, body);
        }

        var number = JsonNode.Parse(body)!["number"]!.GetValue<string>();
        var fresh = NewToken();
        Task<Reply> FindAsync(string phone) => visitor.SendAsync(HttpMethod.Post, "/api/web-shop/orders/find", new { number, phone, trackingToken = fresh });
        Assert.Equal(HttpStatusCode.NotFound, (await FindAsync("0912345679")).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await FindAsync("0912345678")).Status);
        // The second link can look, but not cancel, and the first one stays valid.
        Assert.Contains("\"canCancel\":false", (await TrackAsync(fresh)).Body);
        Assert.Contains("\"canCancel\":true", (await TrackAsync(order.Token)).Body);
        Assert.Equal(HttpStatusCode.NotFound, (await visitor.SendAsync(HttpMethod.Post, "/api/web-shop/orders/cancel", new { token = fresh })).Status);
        Assert.Equal(0, await _shop.CountAsync("orders", $"tracking_hash = '{fresh}' OR found_tracking_hash = '{fresh}'"));

        // Someone who knows the phone number cannot try all order numbers.
        for (var i = 0; i < 9; i++)
        {
            await FindAsync("0912345678");
        }

        Assert.Equal("too_many_guesses", (await FindAsync("+84912345678")).ErrorCode);
        _shop.Factory.Clock.Skip(TimeSpan.FromMinutes(61));
        Assert.Equal(HttpStatusCode.NoContent, (await FindAsync("0912345678")).Status);
    }

    [Fact]
    public async Task A_customer_can_cancel_until_the_shop_has_money_or_packed_the_goods()
    {
        var book = await _shop.AddBookAsync(stock: 3);
        var (first, paid, sent) = (await _shop.PlaceOkAsync(80_000, [(book, 1)]), await _shop.PlaceOkAsync(80_000, [(book, 1)], payment: "BankTransfer"),
            await _shop.PlaceOkAsync(80_000, [(book, 1)]));
        await _shop.RecordTransferAsync(paid, 80_000);
        await _shop.SendAsync(sent);
        Task<Reply> CancelAsync(WebOrder order) =>
            _shop.Factory.CreateBrowser().SendAsync(HttpMethod.Post, "/api/web-shop/orders/cancel", new { order.Token });
        Assert.Equal(HttpStatusCode.NoContent, (await CancelAsync(first)).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await CancelAsync(first)).Status);
        Assert.Equal("cannot_cancel", (await CancelAsync(paid)).ErrorCode);
        Assert.Equal("cannot_cancel", (await CancelAsync(sent)).ErrorCode);
        Assert.Equal((2, 1), await _shop.StockOfAsync(book));
    }

    [Fact]
    public async Task Contacts_are_masked_for_most_people_and_can_be_removed()
    {
        var order = await _shop.PlaceOkAsync(80_000, [(await _shop.AddBookAsync(stock: 1), 1)], phone: "0912345678");
        await _shop.RecordTransferAsync(order, 80_000, reference: "NGUYEN LAN 0912345678");
        var (packer, cashier) = (await _shop.AddStaffAsync([Permission.ManageOnlineOrders]), await _shop.AddStaffAsync([Permission.Sell]));
        Assert.DoesNotContain("Ring twice", (await cashier.Client.SendAsync(HttpMethod.Get, $"/api/orders/{order.Id}")).Body);
        foreach (var path in new[] { "online-orders", $"orders/{order.Id}" })
        {
            var body = (await packer.Client.SendAsync(HttpMethod.Get, $"/api/{path}")).Body;
            Assert.True(!body.Contains("0912345678") && !body.Contains("1 Test Street") && body.Contains("678"), body);
        }

        await _shop.Owner.ConfirmAsync(_device);
        Task<Reply> RemoveAsync() => _shop.PostAsync($"/api/online-orders/{order.Id}/remove-contact", new { });
        Assert.Equal("order_open", (await RemoveAsync()).ErrorCode);
        await _shop.ReportAsync(await _shop.SendAsync(order), "Failed", "Lan 0912345678 moved");
        await _shop.PostAsync($"/api/shipments/{(await _shop.GetOrderAsync(order)).Online!.Shipments[0].Id}/came-back", new
        {
            id = Guid.NewGuid(), lines = (await _shop.GetOrderAsync(order)).Lines.Select(l => new { orderLineId = l.Id, quantity = 1, condition = "Resellable" }),
        });

        // As long as the shop owes money, it needs to know to whom.
        Assert.Equal("refund_open", (await RemoveAsync()).ErrorCode);
        var refund = Guid.NewGuid();
        await _shop.PostAsync("/api/refund-requests", new { id = refund, orderId = order.Id, amount = 80_000, destination = "0912345678 at Bank" });
        await _shop.Owner.ConfirmAsync(_device);
        Assert.Equal(HttpStatusCode.OK, (await _shop.Owner.SendAsync(HttpMethod.Post, $"/api/refund-requests/{refund}/approve")).Status);
        var after = (await RemoveAsync()).Read<OrderResponse>();
        Assert.True(after.Online!.Contact is { IsRemoved: true, Phone: "", Address: null, Note: null });
        Assert.Equal(0, await _shop.CountAsync("order_contacts", "phone LIKE '%345%' OR name = 'Lan'"));
        Assert.Equal(80_000, after.Total);
        // Not in any table, and not in the log that nobody can change either.
        foreach (var (table, columns) in new[] { ("orders", "cancel_reason"), ("shipments", "failure_reason"), ("refund_requests", "destination"),
            ("transfer_references", "text"), ("audit_entries", "summary") })
        {
            Assert.Equal((table, 0L), (table, await _shop.CountAsync(table, $"{columns} LIKE '%912345678%'")));
        }
    }

    [Fact]
    public async Task A_closed_shop_a_hidden_product_and_nonsense_are_refused_with_a_clear_message()
    {
        var book = await _shop.AddBookAsync(stock: 50);
        foreach (var (contact, field) in new (object, string)[]
        {
            (new { phone = "0912345678", address = "1 Street" }, "contact.name"), (new { name = "L", phone = "12", address = "1 Street" }, "contact.phone"),
            (new { name = "L", phone = "0912345678" }, "contact.address"), (new { name = "L", phone = "0912345678", address = "1 Street", email = "x" }, "contact.email"),
        })
        {
            Assert.Contains($"\"{field}\"", (await _shop.PlaceAsync(NewOrder(80_000, [(book, 1)], contact: contact))).Body);
        }

        for (var i = 0; i < 5; i++)
        {
            await _shop.PlaceOkAsync(80_000, [(book, 1)], phone: "0900000001");
        }

        Assert.Equal("too_many_open_orders", (await _shop.PlaceAsync(NewOrder(80_000, [(book, 1)], phone: "+84900000001"))).ErrorCode);
        await _shop.SetAsync("web-pickup", false);
        Assert.Contains("\"delivery\"", (await _shop.PlaceAsync(NewOrder(80_000, [(book, 1)], delivery: "Pickup"))).Body);
        await _shop.Database.ExecuteAsync("UPDATE products SET is_online = false");
        Assert.Equal("not_for_sale", (await _shop.PlaceAsync(NewOrder(80_000, [(book, 1)]))).ErrorCode);
        await _shop.Owner.PublishAsync(new Change("features", "web-shop", new { enabled = false }));
        Assert.Equal(HttpStatusCode.NotFound, (await _shop.PlaceAsync(NewOrder(80_000, [(book, 1)]))).Status);
    }

    [Fact]
    public async Task The_bank_account_that_customers_pay_to_changes_only_after_a_day_and_a_warning()
    {
        await _shop.PlaceOkAsync(80_000, [(await _shop.AddBookAsync(stock: 1), 1)]);
        await _shop.Owner.ConfirmAsync(_device);
        var theirs = new { bankName = "Thief Bank", accountNumber = "666", holder = "THIEF" };
        var asked = await _shop.Owner.SendAsync(HttpMethod.Put, "/api/security/payout-account", theirs);
        Assert.Contains("waitsUntil\":\"2", asked.Body);
        await _shop.RunWorkerAsync();
        Assert.Contains("666 at Thief Bank", _shop.Factory.Mailbox.Mails.Last().Body);
        Assert.Equal("0011012345678", (await _shop.Owner.GetSecurityAsync()).PayoutAccount!.AccountNumber);
        Assert.Null((await _shop.Owner.SendAsync(HttpMethod.Put, "/api/security/payout-account", new { })).Read<Modules.Identity.Application.Security.ChangeOutcome>().WaitsUntil);
        Assert.Null((await _shop.Owner.GetSecurityAsync()).PayoutAccount);
    }

    /// <summary>Sessions end after 12 hours, so the owner signs in again.</summary>
    private async Task LaterAsync(TimeSpan time)
    {
        _shop.Factory.Clock.Skip(time);
        await _shop.Owner.SignInAsync(_device);
    }

    private Task<Reply> CancelAsync(WebOrder order) => _shop.PostAsync($"/api/online-orders/{order.Id}/cancel", new { reason = "Test" });
}
