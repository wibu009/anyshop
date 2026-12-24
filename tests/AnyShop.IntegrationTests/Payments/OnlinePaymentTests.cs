using System.Net;
using System.Text.Json.Nodes;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Outbox;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.IntegrationTests.Identity;
using AnyShop.Modules.Orders.Application.Online.GetOnlineOrders;
using AnyShop.Modules.Orders.Application.Orders.GetOrder;
using AnyShop.Modules.Payments.Application.Gateways.GetGateways;
using AnyShop.Modules.Payments.Application.Gateways.TestGateway;
using AnyShop.VnpaySimulator;
using Microsoft.Extensions.DependencyInjection;
using static AnyShop.IntegrationTests.Abstractions.WebShopClient;

namespace AnyShop.IntegrationTests.Payments;

/// <summary>Paying and refunding through a gateway (rules 6.2, 6.4 to 6.7 and edge cases 9 and 10).</summary>
public sealed class OnlinePaymentTests : IAsyncLifetime
{
    private VnpayServer _vnpay = null!;
    private Shop _shop = null!;
    private SoftwareAuthenticator _device = null!;

    public async ValueTask InitializeAsync()
    {
        _vnpay = await VnpayServer.StartAsync();
        _shop = await Shop.StartAsync(_vnpay.Settings);
        _device = await _shop.OpenWebShopAsync();
        await SetUpAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await _shop.DisposeAsync();
        await _vnpay.DisposeAsync();
    }

    [Fact]
    public async Task A_customer_pays_and_the_order_can_be_sent()
    {
        var order = await OrderAsync();
        Assert.Equal("WaitingForPayment", (await _shop.TrackAsync(order)).Stage);
        Assert.Equal("not_paid", (await _shop.PostAsync("/api/shipments", new { id = Guid.NewGuid(), orderId = order.Id, carrier = "X" })).ErrorCode);

        var payment = await PayAsync(order);
        // The secret of the order never reaches the gateway.
        Assert.DoesNotContain(payment.Request.Values, v => v.Contains(order.Token));
        Assert.Equal("00", await NotifyAsync(payment));
        var paid = await _shop.GetOrderAsync(order);
        Assert.Equal(("Paid", "Confirmed", "Gateway", 80_000m, payment.Number), (paid.PaymentStatus, paid.Status, paid.Payments[0].Method, paid.Payments[0].Amount, paid.Payments[0].Reference));
        Assert.Equal("Preparing", (await _shop.TrackAsync(order)).Stage);
        await _shop.ReportAsync(await _shop.SendAsync(order), "Delivered");
        Assert.Equal("Completed", (await _shop.GetOrderAsync(order)).Status);
        await _shop.CheckBooksAsync();
    }

    /// <summary>Edge case 9: twice, at the same moment, from the message, the customer and the background work.</summary>
    [Fact]
    public async Task Money_counts_once_no_matter_how_often_and_from_where_the_news_comes()
    {
        var order = await OrderAsync();
        var payment = await PayAsync(order);
        await _shop.Database.OverlapAsync($"SELECT 1 FROM orders WHERE id = '{order.Id}' FOR UPDATE",
            async () => await NotifyAsync(payment), async () => await NotifyAsync(payment),
            async () => (await CheckAsync(order)).Status.ToString());
        Assert.Equal("02", await NotifyAsync(payment));
        await WorkAsync(TimeSpan.FromMinutes(5));
        Assert.Equal(80_000, Assert.Single((await _shop.GetOrderAsync(order)).Payments).Amount);
        await _shop.CheckBooksAsync();
    }

    /// <summary>Edge case 9: too small and too large.</summary>
    [Theory]
    [InlineData(50_000, "PartiallyPaid", 0, "not_paid")]
    [InlineData(100_000, "Paid", 20_000, null)]
    public async Task Another_amount_than_expected_counts_as_what_it_is(int amount, string status, int owed, string? sending)
    {
        var order = await OrderAsync();
        await NotifyAsync(await PayAsync(order, pays: amount));
        var paid = await _shop.GetOrderAsync(order);
        Assert.Equal((status, (decimal)owed, (decimal)amount), (paid.PaymentStatus, paid.Online!.Owed, paid.Payments.Single().Amount));
        var sent = await _shop.PostAsync("/api/shipments", new { id = Guid.NewGuid(), orderId = order.Id, carrier = "X" });
        Assert.Equal(sending, sent.Status == HttpStatusCode.OK ? null : sent.ErrorCode);
        if (sending is not null)
        {
            // The customer can pay the rest.
            Assert.Equal(3_000_000, (await PayAsync(order)).Asked);
        }

        await _shop.CheckBooksAsync();
    }

    /// <summary>Edge cases 9 and 10: the order ended before the money came, or at the same moment.</summary>
    [Theory]
    [InlineData("before")]
    [InlineData("after")]
    [InlineData("long after")]
    public async Task Money_that_meets_the_end_of_the_order_is_recorded_and_the_order_kept_or_the_money_owed(string when)
    {
        var order = await OrderAsync();
        var payment = await PayAsync(order);
        await LaterAsync(TimeSpan.FromMinutes(61));
        if (when == "long after")
        {
            await _shop.ExpireOrdersAsync();
            await LaterAsync(TimeSpan.FromDays(2));
            await NotifyAsync(payment);
        }
        else
        {
            Func<Task<bool>>[] both = [async () => { await _shop.ExpireOrdersAsync(); return true; }, async () => await NotifyAsync(payment) == "00"];
            await _shop.Database.OverlapInOrderAsync($"SELECT 1 FROM orders WHERE id = '{order.Id}' FOR UPDATE", when == "before" ? [both[1], both[0]] : both);
        }

        var after = await _shop.GetOrderAsync(order);
        Assert.Equal(80_000, Assert.Single(after.Payments).Amount);
        Assert.Equal(when == "before" ? ("Confirmed", 0m) : ("Cancelled", 80_000m), (after.Status, after.Online!.Owed));
        Assert.Contains(await _shop.GetAsync<List<OnlineOrderSummary>>("/api/online-orders?open=true"), o => o.Id == order.Id);
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task A_message_without_a_valid_signature_or_for_nothing_changes_nothing()
    {
        var order = await OrderAsync();
        var payment = await PayAsync(order);
        var real = Simulator.Notify(payment);
        Assert.Equal("97", await NotifyAsync(real.Replace("vnp_Amount=8000000", "vnp_Amount=9000000")));
        Assert.Equal("97", await NotifyAsync(real + "&vnp_Amount=9000000"));
        Assert.Equal("97", await NotifyAsync(Simulator.Notify(payment, "someone else")));
        Assert.Equal("97", await NotifyAsync("x=1"));
        var stranger = _vnpay.Simulator.Open(ReplaceReference(payment));
        stranger!.Status = "00";
        Assert.Equal("01", await NotifyAsync(stranger));
        Assert.Equal(HttpStatusCode.NotFound, (await _shop.Factory.CreateBrowser().SendAsync(HttpMethod.Get, "/api/gateways/other/notify?x=1")).Status);

        // Coming back to the shop proves nothing. Only the gateway does, when the shop asks it.
        payment.Status = "01";
        await CheckAsync(order);
        Assert.Empty((await _shop.GetOrderAsync(order)).Payments);
        payment.Status = "00";
        await CheckAsync(order);
        Assert.Single((await _shop.GetOrderAsync(order)).Payments);
    }

    /// <summary>The message can get lost, and the gateway can be away for a while.</summary>
    [Fact]
    public async Task The_shop_finds_out_by_itself_and_a_failed_try_does_not_stop_the_next_one()
    {
        var (lost, failed) = (await OrderAsync(), await OrderAsync());
        var (first, second) = (await PayAsync(lost), await PayAsync(failed));
        second.Status = "24";
        _vnpay.Simulator.Trouble = Trouble.Unreachable;
        await WorkAsync(TimeSpan.FromMinutes(3));
        Assert.Empty((await _shop.GetOrderAsync(lost)).Payments);
        _vnpay.Simulator.Trouble = Trouble.None;
        await WorkAsync(TimeSpan.FromMinutes(5));
        Assert.Single((await _shop.GetOrderAsync(lost)).Payments);

        Assert.Equal((true, false), ((await _shop.TrackAsync(failed)).Online!.Problem is not null, (await _shop.TrackAsync(failed)).Online!.IsBeingChecked));
        await NotifyAsync(await PayAsync(failed));
        Assert.Equal("Paid", (await _shop.GetOrderAsync(failed)).PaymentStatus);
        Assert.Equal("nothing_to_pay", (await StartAsync(failed)).ErrorCode);
        Assert.Equal(["Failed", "Paid"], (await _shop.GetOrderAsync(failed)).Online!.GatewayPayments.Select(p => p.Status));
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task A_refund_goes_back_the_way_it_came_and_counts_when_the_gateway_confirms_it()
    {
        var (order, payment) = await CancelledAfterPayingAsync();
        _vnpay.Simulator.RefundStatus = "05";
        Assert.Equal("refund_too_large", (await RefundAsync(payment, 80_001)).ErrorCode);
        var id = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.OK, (await RefundAsync(payment, 50_000, id)).Status);
        Assert.Equal(HttpStatusCode.OK, (await RefundAsync(payment, 50_000, id)).Status);
        Assert.Equal("request_id_reused", (await RefundAsync(payment, 40_000, id)).ErrorCode);
        Assert.Equal("refund_waiting", (await RefundAsync(payment, 30_000)).ErrorCode);
        await WorkAsync(TimeSpan.Zero);

        // It is on its way, so nobody can pay the same money back in another way.
        var waiting = await _shop.GetOrderAsync(order);
        Assert.Equal((80_000m, 0, "Waiting"), (waiting.Online!.Owed, waiting.Refunds.Count, waiting.Online.GatewayRefunds[0].Status));
        Assert.Equal("refund_too_large", (await _shop.PostAsync("/api/refund-requests", new { id = Guid.NewGuid(), orderId = order.Id, amount = 30_001, destination = "123" })).ErrorCode);
        await _shop.CheckBooksAsync();

        // The bank has it now, and can still refuse.
        payment.Refunds.Single().Status = "06";
        await WorkAsync(TimeSpan.FromMinutes(2));
        Assert.Empty((await _shop.GetOrderAsync(order)).Refunds);
        payment.Refunds.Single().Status = "00";
        await WorkAsync(TimeSpan.FromMinutes(6));
        var done = await _shop.GetOrderAsync(order);
        Assert.Equal((30_000m, 50_000m, "Gateway"), (done.Online!.Owed, done.Refunds.Single().Amount, done.Refunds[0].Method));
        _vnpay.Simulator.RefundStatus = "00";
        await RefundAsync(payment, 30_000);
        await WorkAsync(TimeSpan.Zero);
        Assert.Equal((0m, "Refunded"), ((await _shop.GetOrderAsync(order)).Online!.Owed, (await _shop.GetOrderAsync(order)).PaymentStatus));
        Assert.Equal(8_000_000, payment.Refunds.Sum(r => r.Amount));
        await _shop.CheckBooksAsync();
    }

    /// <summary>Rule 6.7: a timeout means unknown, so the shop asks before it sends anything again.</summary>
    [Theory]
    [InlineData(Trouble.AnswerIsLost)]
    [InlineData(Trouble.Unreachable)]
    public async Task A_refund_without_an_answer_is_never_paid_twice(Trouble trouble)
    {
        await UntilMorningAsync();
        var (order, payment) = await CancelledAfterPayingAsync();
        await RefundAsync(payment, 80_000);
        _vnpay.Simulator.Trouble = trouble;
        await WorkAsync(TimeSpan.Zero);
        await WorkAsync(TimeSpan.FromMinutes(6));
        Assert.Empty((await _shop.GetOrderAsync(order)).Refunds);
        _vnpay.Simulator.Trouble = Trouble.None;
        await WorkAsync(TimeSpan.FromMinutes(6));
        Assert.Equal(80_000, Assert.Single((await _shop.GetOrderAsync(order)).Refunds).Amount);
        Assert.Single(payment.Refunds);
        await _shop.CheckBooksAsync();
    }

    /// <summary>The backup is from the moment before the refund left. The gateway remembers it, so the shop must ask first.</summary>
    [Fact]
    public async Task A_restored_backup_does_not_send_a_refund_again()
    {
        var (order, payment) = await CancelledAfterPayingAsync();
        await RefundAsync(payment, 80_000);
        await WorkAsync(TimeSpan.Zero);
        await _shop.Database.ExecuteAsync("""
            ALTER TABLE refunds DISABLE TRIGGER USER; DELETE FROM refunds; ALTER TABLE refunds ENABLE TRIGGER USER;
            ALTER TABLE gateway_refunds DISABLE TRIGGER USER; UPDATE gateway_refunds SET status = 'Waiting', closed_at = NULL; ALTER TABLE gateway_refunds ENABLE TRIGGER USER;
            UPDATE outbox_messages SET done_at = NULL, attempts = 0 WHERE kind = 'gateway-refund';
            """);
        await _shop.Database.ExecuteAsync(await File.ReadAllTextAsync(Path.Combine(Shop.RepositoryFolder, "ops", "after-restore.sql")));
        await _shop.Owner.SignInAsync(_device);
        // A gateway that does not recognize the ID of a request after a while would pay again.
        payment.Refunds.Add(payment.Refunds[0] with { RequestId = "forgotten" });
        payment.Refunds.RemoveAt(0);
        await WorkAsync(TimeSpan.FromMinutes(1));
        Assert.Single(payment.Refunds);
        Assert.Equal(80_000, Assert.Single((await _shop.GetOrderAsync(order)).Refunds).Amount);
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task A_person_decides_when_the_gateway_gives_no_clear_answer()
    {
        var (order, payment) = await CancelledAfterPayingAsync();
        var id = Guid.NewGuid();
        await RefundAsync(payment, 80_000, id);
        await _shop.Owner.ConfirmAsync(_device);
        Task<Reply> DecideAsync() => _shop.PostAsync($"/api/gateway-refunds/{id}/decide", new { isPaidBack = true });
        Assert.Equal("refund_closed", (await DecideAsync()).ErrorCode);
        _vnpay.Simulator.Trouble = Trouble.WrongSignature;
        for (var i = 0; i < 9; i++)
        {
            await WorkAsync(TimeSpan.FromMinutes(31));
        }

        Assert.True((await _shop.GetOrderAsync(order)).Online!.GatewayRefunds[0].NeedsPerson);
        await _shop.Owner.ConfirmAsync(_device);
        Assert.Equal(HttpStatusCode.OK, (await DecideAsync()).Status);
        Assert.Equal((0m, 1), ((await _shop.GetOrderAsync(order)).Online!.Owed, (await _shop.GetOrderAsync(order)).Refunds.Count));
        _vnpay.Simulator.Trouble = Trouble.None;
        await WorkAsync(TimeSpan.FromHours(4));
        Assert.Single((await _shop.GetOrderAsync(order)).Refunds);
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task Refunds_through_the_gateway_count_for_the_limits_and_need_a_permission_and_a_person()
    {
        var (_, payment) = await CancelledAfterPayingAsync();
        var (boss, clerk) = (await _shop.AddStaffAsync([Permission.ApproveRefunds], maxRefund: 50_000), await _shop.AddStaffAsync([Permission.ConfirmPayments]));
        Task<Reply> AsAsync(HttpClient who, int amount) =>
            who.SendAsync(HttpMethod.Post, "/api/gateway-refunds", new { id = Guid.NewGuid(), paymentId = Guid.Parse(payment.Reference), amount });
        Assert.Equal(HttpStatusCode.Forbidden, (await AsAsync(clerk.Client, 1_000)).Status);
        Assert.Equal("refund_over_limit", (await AsAsync(boss.Client, 50_001)).ErrorCode);
        await _shop.Owner.ConfirmAsync(_device);
        await _shop.Owner.SetRefundLimitAsync(40_000);
        Assert.Equal("daily_refund_limit", (await AsAsync(boss.Client, 40_001)).ErrorCode);
        Assert.Equal(HttpStatusCode.OK, (await AsAsync(boss.Client, 40_000)).Status);

        // Also while it waits, and for another order.
        var (_, other) = await CancelledAfterPayingAsync();
        Assert.Equal("daily_refund_limit", (await RefundAsync(other, 1_000)).ErrorCode);
    }

    [Fact]
    public async Task Saved_keys_cannot_be_read_back_anywhere()
    {
        foreach (var path in new[] { "payment-gateways", "security", "audit-log", "configuration", "configuration/settings" })
        {
            Assert.DoesNotContain(Simulator.MerchantSecret, (await _shop.Owner.SendAsync(HttpMethod.Get, $"/api/{path}")).Body);
        }

        // Not in any column of any table either, and a box does not open with another key.
        foreach (var (table, column) in new[] { ("gateway_setups", "secrets"), ("gateway_setups", "values"), ("pending_changes", "content"), ("pending_changes", "summary"),
            ("audit_entries", "summary"), ("notifications", "body") })
        {
            Assert.Equal(0, await _shop.CountAsync(table, $"\"{column}\"::text LIKE '%{Simulator.MerchantSecret}%'"));
        }

        var setup = (await GatewayAsync()).Setup!;
        Assert.Equal(["code"], setup.Values.Keys);
        await using var other = new ShopFactory(_shop.Database.ConnectionString)
        {
            Settings = new() { ["Gateways:Vnpay:Simulator"] = _vnpay.Address.ToString(), ["Secrets:Key"] = Convert.ToBase64String(new byte[32]) },
        };
        var order = await OrderAsync();
        Assert.Equal("secrets_removed", (await other.CreateBrowser().SendAsync(HttpMethod.Post, "/api/web-shop/orders/pay", new { order.Token })).ErrorCode);
    }

    [Fact]
    public async Task Other_keys_wait_a_day_need_a_new_test_and_turning_off_works_at_once()
    {
        var theirs = new { environment = "Practice", values = new { code = "THIEF", secret = "x" } };
        _shop.Factory.Clock.Skip(Confirmation.Lifetime);
        Assert.Equal("confirmation_needed", (await PutAsync(theirs)).ErrorCode);
        await PayAsync(await OrderAsync());
        await _shop.Owner.ConfirmAsync(_device);
        Assert.Contains("waitsUntil\":\"2", (await PutAsync(theirs)).Body);
        await _shop.RunWorkerAsync();
        Assert.Contains("on the account THIEF", _shop.Factory.Mailbox.Mails.Last().Body);
        Assert.Equal((Simulator.MerchantCode, true), ((await GatewayAsync()).Setup!.Values["code"], (await GatewayAsync()).Setup!.IsEnabled));

        var old = await OrderAsync();
        var payment = await PayAsync(old);
        await LaterAsync(TimeSpan.FromHours(25));
        await _shop.RunWorkerAsync();
        Assert.Equal(("THIEF", false, null), ((await GatewayAsync()).Setup!.Values["code"], (await GatewayAsync()).Setup!.IsEnabled, (await GatewayAsync()).Setup!.TestedAt));
        await _shop.Owner.ConfirmAsync(_device);
        Assert.Equal("gateway_not_tested", (await _shop.PostAsync("/api/payment-gateways/vnpay/enable", new { })).ErrorCode);

        // What came in with the old keys still counts.
        Assert.Equal("00", await NotifyAsync(payment));
        var stranger = await _shop.AddStaffAsync(Enum.GetValues<Permission>());
        Assert.Equal(HttpStatusCode.Forbidden, (await stranger.Client.SendAsync(HttpMethod.Get, "/api/payment-gateways")).Status);
        await _shop.Owner.ConfirmAsync(_device);
        Assert.Contains("waitsUntil\":null", (await PutAsync(new { })).Body);
        Assert.Null((await GatewayAsync()).Setup);
        Assert.Equal(0, await _shop.CountAsync("gateway_setups", "secrets IS NOT NULL"));
    }

    [Fact]
    public async Task Without_a_gateway_a_key_or_the_right_place_nobody_can_pay_online()
    {
        await _shop.PostAsync("/api/payment-gateways/vnpay/disable", new { });
        var book = await _shop.AddBookAsync(stock: 1);
        Assert.Contains("\"payment\"", (await _shop.PlaceAsync(NewOrder(80_000, [(book, 1)], payment: "Online"))).Body);
        await _shop.Owner.ConfirmAsync(_device);
        Assert.Contains("\"environment\"", (await PutAsync(new { values = new { code = "A", secret = "B" } })).Body);
        Assert.Contains("\"values.secret\"", (await PutAsync(new { environment = "Practice", values = new { code = "A" } })).Body);

        await using var poor = new ShopFactory(_shop.Database.ConnectionString) { Settings = new() { ["Secrets:Key"] = "" } };
        var gateways = await System.Net.Http.Json.HttpClientJsonExtensions.GetFromJsonAsync<GatewaysResponse>(await SignInWithDeviceAsync(poor), "/api/payment-gateways", ShopFactory.Json);
        Assert.False(gateways!.CanKeepSecrets);
        Assert.DoesNotContain(Modules.Payments.Application.Gateways.GatewayEnvironment.Practice, gateways.Gateways[0].Environments);

        // The practice gateway takes any money, so a real server refuses to start with it.
        await using var real = new ShopFactory(_shop.Database.ConnectionString) { EnvironmentName = "Production", Settings = _vnpay.Settings };
        Assert.Contains("Simulator", Assert.ThrowsAny<Exception>(() => real.Services).ToString());
    }

    /// <summary>Otherwise a table row stays that is worked on forever, with an error each time.</summary>
    [Fact]
    public async Task The_background_work_comes_to_an_end()
    {
        var (paid, unfinished) = (await OrderAsync(), await OrderAsync());
        await NotifyAsync(await PayAsync(paid));
        (await PayAsync(unfinished)).Status = "01";
        await WorkAsync(TimeSpan.FromHours(1));
        await WorkAsync(TimeSpan.FromHours(1));
        Assert.Equal(0, await _shop.CountAsync("outbox_messages", "done_at IS NULL OR last_error IS NOT NULL"));
        Assert.Equal("Abandoned", (await _shop.GetOrderAsync(unfinished)).Online!.GatewayPayments[0].Status);

        // The owner removes the keys while somebody pays.
        var cut = await OrderAsync();
        await PayAsync(cut);
        await _shop.Owner.ConfirmAsync(_device);
        await PutAsync(new { });
        await WorkAsync(TimeSpan.FromMinutes(5));
        Assert.Equal(0, await _shop.CountAsync("outbox_messages", "done_at IS NULL OR last_error IS NOT NULL"));
        Assert.Contains("keys were removed", (await _shop.GetOrderAsync(cut)).Online!.GatewayPayments[0].Detail);
    }

    /// <summary>The gateway describes only the last refund, which can be another one of the same amount.</summary>
    [Theory]
    [InlineData("00")]
    [InlineData("09")]
    public async Task The_answer_about_one_refund_is_not_taken_for_another(string first)
    {
        await UntilMorningAsync();
        var (order, payment) = await CancelledAfterPayingAsync();
        _vnpay.Simulator.RefundStatus = first;
        await RefundAsync(payment, 40_000);
        await WorkAsync(TimeSpan.Zero);
        _vnpay.Simulator.Trouble = Trouble.Unreachable;
        await RefundAsync(payment, 40_000);
        await WorkAsync(TimeSpan.Zero);
        _vnpay.Simulator.Trouble = Trouble.None;
        for (var i = 0; i < 9; i++)
        {
            await WorkAsync(TimeSpan.FromMinutes(31));
        }

        var second = (await _shop.GetOrderAsync(order)).Online!.GatewayRefunds[1];
        Assert.Equal(("Waiting", true), (second.Status, second.NeedsPerson));
        Assert.Single(payment.Refunds);
        await _shop.CheckBooksAsync();
    }

    /// <summary>VNPAY recognizes a repeated request only on the same day.</summary>
    [Fact]
    public async Task A_refund_is_not_sent_again_on_another_day()
    {
        var (order, payment) = await CancelledAfterPayingAsync();
        await RefundAsync(payment, 80_000);
        _vnpay.Simulator.Trouble = Trouble.Unreachable;
        await WorkAsync(TimeSpan.Zero);
        _vnpay.Simulator.Trouble = Trouble.None;
        await LaterAsync(TimeSpan.FromDays(1));
        await WorkAsync(TimeSpan.Zero);
        Assert.Empty(payment.Refunds);
        Assert.True((await _shop.GetOrderAsync(order)).Online!.GatewayRefunds[0].NeedsPerson);
        await WorkAsync(TimeSpan.FromHours(4));
        Assert.Empty(payment.Refunds);
    }

    /// <summary>The person may be paying it back in the portal at this moment.</summary>
    [Fact]
    public async Task Nothing_is_sent_once_a_person_has_to_decide()
    {
        await UntilMorningAsync();
        var (order, payment) = await CancelledAfterPayingAsync();
        await RefundAsync(payment, 80_000);
        _vnpay.Simulator.Trouble = Trouble.Unreachable;
        for (var i = 0; i < 9; i++)
        {
            await WorkAsync(TimeSpan.FromMinutes(31));
        }

        Assert.True((await _shop.GetOrderAsync(order)).Online!.GatewayRefunds[0].NeedsPerson);
        _vnpay.Simulator.Trouble = Trouble.None;
        await WorkAsync(TimeSpan.FromHours(3));
        Assert.Empty(payment.Refunds);
    }

    /// <summary>Rule 6.4: the customer was charged, so the shop must not forget it.</summary>
    [Fact]
    public async Task Money_that_the_gateway_keeps_back_stays_in_the_list_of_work()
    {
        var order = await OrderAsync();
        var payment = await PayAsync(order);
        payment.Status = "07";
        Assert.Equal("00", await NotifyAsync(payment));
        Assert.Equal("payment_is_checked", (await StartAsync(order)).ErrorCode);
        await LaterAsync(TimeSpan.FromMinutes(61));
        await _shop.ExpireOrdersAsync();
        await LaterAsync(TimeSpan.FromDays(3));
        await WorkAsync(TimeSpan.Zero);
        var waiting = Assert.Single(await _shop.GetAsync<List<OnlineOrderSummary>>("/api/online-orders?open=true"));
        Assert.Equal(("Cancelled", true), (waiting.Status, waiting.IsMoneyHeld));
        payment.Status = "00";
        await WorkAsync(TimeSpan.FromHours(4));
        Assert.Equal((80_000m, "Paid"), ((await _shop.GetOrderAsync(order)).Online!.Owed, (await _shop.GetOrderAsync(order)).Online!.GatewayPayments[0].Status));

        // A late doubt about a payment that is recorded changes nothing.
        payment.Status = "07";
        Assert.Equal("00", await NotifyAsync(payment));
        Assert.Equal("Paid", (await _shop.GetOrderAsync(order)).Online!.GatewayPayments[0].Status);
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task The_same_debt_is_not_paid_back_through_the_gateway_and_to_a_bank_account()
    {
        var (order, payment) = await HalfReturnedAsync();
        Task<Reply> AskAsync(Guid id) => _shop.PostAsync("/api/refund-requests", new { id, orderId = order.Id, amount = 80_000, destination = "123" });
        Assert.Equal("original_source", (await AskAsync(Guid.NewGuid())).ErrorCode);

        // Only when the gateway refuses, the money can go to a bank account.
        _vnpay.Simulator.RefundStatus = "09";
        await RefundAsync(payment, 80_000);
        await WorkAsync(TimeSpan.Zero);
        var id = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.OK, (await AskAsync(id)).Status);
        Assert.Equal("refund_too_large", (await RefundAsync(payment, 80_000)).ErrorCode);
        await _shop.Owner.ConfirmAsync(_device);
        Assert.Equal(HttpStatusCode.OK, (await _shop.PostAsync($"/api/refund-requests/{id}/approve", new { })).Status);
        Assert.Equal((80_000m, 0m), ((await _shop.GetOrderAsync(order)).Refunds.Sum(r => r.Amount), (await _shop.GetOrderAsync(order)).Online!.Owed));
        await _shop.CheckBooksAsync();
    }

    /// <summary>The request is older than the refund through the gateway, for example because the page was open for long.</summary>
    [Fact]
    public async Task A_request_is_not_approved_for_a_debt_that_is_paid()
    {
        var (order, payment) = await HalfReturnedAsync();
        _vnpay.Simulator.RefundStatus = "09";
        await RefundAsync(payment, 80_000);
        await WorkAsync(TimeSpan.Zero);
        var id = Guid.NewGuid();
        await _shop.PostAsync("/api/refund-requests", new { id, orderId = order.Id, amount = 80_000, destination = "123" });
        await _shop.Database.ExecuteAsync($"UPDATE orders SET owed = 30000 WHERE id = '{order.Id}'");
        await _shop.Owner.ConfirmAsync(_device);
        Assert.Equal("refund_too_large", (await _shop.PostAsync($"/api/refund-requests/{id}/approve", new { })).ErrorCode);
    }

    /// <summary>Rule 6.6. Otherwise somebody pays with a stolen card and leaves with cash.</summary>
    [Fact]
    public async Task Money_from_the_gateway_is_not_paid_out_in_cash()
    {
        var order = await OrderAsync();
        await NotifyAsync(await PayAsync(order));
        await _shop.ReportAsync(await _shop.SendAsync(order), "Delivered");
        Assert.Equal("original_source", (await TakeBackAsync(order, refundLater: false)).ErrorCode);
        Assert.Equal(HttpStatusCode.Created, (await TakeBackAsync(order, refundLater: true)).Status);
        Assert.Equal(80_000, (await _shop.GetOrderAsync(order)).Online!.Owed);
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task Entering_the_same_keys_again_loses_no_message()
    {
        await _shop.PostAsync("/api/payment-gateways/vnpay/disable", new { });
        await SetUpAsync();
        var payment = await PayAsync(await OrderAsync());
        Assert.Equal("00", await NotifyAsync(payment));
    }

    [Fact]
    public async Task A_server_with_another_key_for_secrets_gives_up_no_payment()
    {
        var order = await OrderAsync();
        await PayAsync(order);
        await using (var other = new ShopFactory(_shop.Database.ConnectionString)
        {
            Settings = new() { ["Gateways:Vnpay:Simulator"] = _vnpay.Address.ToString(), ["Secrets:Key"] = Convert.ToBase64String(new byte[32]) },
        })
        {
            for (var day = 0; day < 3; day++)
            {
                other.Clock.Skip(TimeSpan.FromDays(1));
                await WorkAsync(other);
            }
        }

        _shop.Factory.Clock.Skip(TimeSpan.FromDays(4));
        await WorkAsync(_shop.Factory);
        await _shop.Owner.SignInAsync(_device);
        Assert.Single((await _shop.GetOrderAsync(order)).Payments);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Turning_a_gateway_on_while_its_keys_are_removed_leaves_nothing_half_done(bool removeFirst)
    {
        await _shop.PostAsync("/api/payment-gateways/vnpay/disable", new { });
        await _shop.Owner.ConfirmAsync(_device);
        Func<Task<Reply>>[] both = [async () => await PutAsync(new { }), async () => await _shop.PostAsync("/api/payment-gateways/vnpay/enable", new { })];
        await _shop.Database.OverlapInOrderAsync("SELECT 1 FROM gateway_setups FOR UPDATE", removeFirst ? both : [both[1], both[0]]);
        Assert.Equal(0, await _shop.CountAsync("gateway_setups", "is_enabled"));
    }

    [Fact]
    public async Task One_order_cannot_start_any_number_of_payments()
    {
        var order = await OrderAsync();
        for (var i = 0; i < 5; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await StartAsync(order)).Status);
        }

        Assert.Equal("payment_is_checked", (await StartAsync(order)).ErrorCode);
    }

    /// <summary>Two pieces, paid online and delivered. One comes back.</summary>
    private async Task<(WebOrder Order, SimulatedPayment Payment)> HalfReturnedAsync()
    {
        var order = await _shop.PlaceOkAsync(160_000, [(await _shop.AddBookAsync(stock: 2), 2)], payment: "Online");
        var payment = await PayAsync(order);
        await NotifyAsync(payment);
        await _shop.ReportAsync(await _shop.SendAsync(order), "Delivered");
        Assert.Equal(HttpStatusCode.Created, (await TakeBackAsync(order, refundLater: true)).Status);
        return (order, payment);
    }

    private async Task<Reply> TakeBackAsync(WebOrder order, bool refundLater) => await _shop.PostAsync("/api/returns", new
    {
        id = Guid.NewGuid(), orderId = order.Id, refundLater,
        lines = new[] { new { orderLineId = (await _shop.GetOrderAsync(order)).Lines[0].Id, quantity = 1, condition = "Resellable" } },
    });

    /// <summary>So a test about the same day does not run into midnight of Vietnam.</summary>
    private async Task UntilMorningAsync()
    {
        var now = _shop.Factory.Clock.GetUtcNow();
        await LaterAsync(now.Date.AddDays(1).AddHours(1) - now.UtcDateTime);
    }

    private async Task<HttpClient> SignInWithDeviceAsync(ShopFactory factory)
    {
        var client = factory.CreateBrowser();
        await client.SignInAsync(_device);
        return client;
    }

    private Task<Reply> PutAsync(object body) => _shop.Owner.SendAsync(HttpMethod.Put, "/api/payment-gateways/vnpay", body);

    private async Task<GatewayResponse> GatewayAsync() => (await _shop.GetAsync<GatewaysResponse>("/api/payment-gateways")).Gateways.Single();

    /// <summary>The way an owner does it: keys, a test payment, and then customers can use it.</summary>
    private async Task SetUpAsync()
    {
        await _shop.Owner.ConfirmAsync(_device);
        var saved = await PutAsync(new { environment = "Practice", values = new { code = Simulator.MerchantCode, secret = Simulator.MerchantSecret } });
        Assert.True(saved.Status == HttpStatusCode.OK, saved.Body);
        Assert.Equal("gateway_not_tested", (await _shop.PostAsync("/api/payment-gateways/vnpay/enable", new { })).ErrorCode);
        var test = Visit(await _shop.PostAsync("/api/payment-gateways/vnpay/test", new { }));
        Assert.False((await CheckTestAsync()).IsPassed);
        test.Status = "00";
        Assert.True((await CheckTestAsync()).IsPassed);
        var enabled = await _shop.PostAsync("/api/payment-gateways/vnpay/enable", new { });
        Assert.True(enabled.Status == HttpStatusCode.NoContent, enabled.Body);

        async Task<TestOutcome> CheckTestAsync() => (await _shop.PostAsync("/api/payment-gateways/vnpay/check-test", new { })).Read<TestOutcome>();
    }

    private async Task<WebOrder> OrderAsync() => await _shop.PlaceOkAsync(80_000, [(await _shop.AddBookAsync(stock: 1), 1)], payment: "Online");

    private Task<Reply> StartAsync(WebOrder order) => _shop.Factory.CreateBrowser().SendAsync(HttpMethod.Post, "/api/web-shop/orders/pay", new { order.Token });

    private Task<Reply> CheckAsync(WebOrder order) => _shop.Factory.CreateBrowser().SendAsync(HttpMethod.Post, "/api/web-shop/orders/check-payment", new { order.Token });

    /// <summary>The customer goes to the gateway and pays there. The shop does not know about it yet.</summary>
    private async Task<SimulatedPayment> PayAsync(WebOrder order, decimal? pays = null)
    {
        var payment = Visit(await StartAsync(order));
        payment.Status = "00";
        payment.Amount = (long)(pays * 100 ?? payment.Asked);
        return payment;
    }

    private SimulatedPayment Visit(Reply started)
    {
        Assert.True(started.Status == HttpStatusCode.OK, started.Body);
        return _vnpay.Simulator.Open(new Uri(JsonNode.Parse(started.Body)!.GetValue<string>()).Query)!;
    }

    private Task<string> NotifyAsync(SimulatedPayment payment) => NotifyAsync(Simulator.Notify(payment));

    /// <returns>The code that the gateway gets as an answer.</returns>
    private async Task<string> NotifyAsync(string query) => JsonNode.Parse(
        (await _shop.Factory.CreateBrowser().SendAsync(HttpMethod.Get, $"/api/gateways/vnpay/notify?{query}")).Body)!["RspCode"]!.GetValue<string>();

    /// <summary>The same signed request for a payment that the shop never started.</summary>
    private static string ReplaceReference(SimulatedPayment payment)
    {
        var values = payment.Request.ToDictionary(v => v.Key, v => v.Key == "vnp_TxnRef" ? Guid.NewGuid().ToString("N") : v.Value);
        var query = string.Join('&', values.OrderBy(v => v.Key, StringComparer.Ordinal).Select(v => $"{WebUtility.UrlEncode(v.Key)}={WebUtility.UrlEncode(v.Value)}"));
        var signature = System.Security.Cryptography.HMACSHA512.HashData(System.Text.Encoding.UTF8.GetBytes(Simulator.MerchantSecret), System.Text.Encoding.UTF8.GetBytes(query));
        return $"{query}&vnp_SecureHash={Convert.ToHexStringLower(signature)}";
    }

    private async Task<(WebOrder Order, SimulatedPayment Payment)> CancelledAfterPayingAsync()
    {
        var order = await OrderAsync();
        var payment = await PayAsync(order);
        await NotifyAsync(payment);
        await _shop.PostAsync($"/api/online-orders/{order.Id}/cancel", new { reason = "Test" });
        return (order, payment);
    }

    private Task<Reply> RefundAsync(SimulatedPayment payment, decimal amount, Guid? id = null) =>
        _shop.PostAsync("/api/gateway-refunds", new { id = id ?? Guid.NewGuid(), paymentId = Guid.Parse(payment.Reference), amount });

    /// <summary>Lets time pass, and does the background work that is due then.</summary>
    private async Task WorkAsync(TimeSpan later)
    {
        _shop.Factory.Clock.Skip(later);
        await WorkAsync(_shop.Factory);
    }

    private static async Task WorkAsync(ShopFactory factory)
    {
        for (var more = true; more;)
        {
            await using var scope = factory.Services.CreateAsyncScope();
            more = await scope.ServiceProvider.GetRequiredService<IOutboxProcessor>().ProcessNextAsync(CancellationToken.None);
        }
    }

    /// <summary>Sessions end after 12 hours, so the owner signs in again.</summary>
    private async Task LaterAsync(TimeSpan time)
    {
        _shop.Factory.Clock.Skip(time);
        await _shop.Owner.SignInAsync(_device);
    }
}
