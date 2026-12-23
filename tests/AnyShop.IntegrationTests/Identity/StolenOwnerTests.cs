using System.Net;
using AnyShop.Common.Application.Access;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.IntegrationTests.Orders;
using AnyShop.Modules.Identity.Application.Auditing.GetAuditLog;
using AnyShop.Modules.Identity.Application.Passkeys.GetPasskeys;
using AnyShop.Modules.Identity.Application.Security;
using AnyShop.Modules.Orders.Application.Orders.GetOrder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.IntegrationTests.Identity;

/// <summary>
/// The section "Stolen admin account" in docs/SECURITY.md. The shop is open for business, and a thief has the
/// owner's password or an open session, but not the device.
/// </summary>
public sealed class StolenOwnerTests : IAsyncLifetime
{
    private readonly SoftwareAuthenticator _phone = new();
    private Shop _shop = null!;

    public async ValueTask InitializeAsync()
    {
        _shop = await Shop.StartAsync();
        await _shop.Owner.ConfirmAsync();
        // Before the first sale, the shop is still being set up, so nothing waits.
        Assert.Null((await _shop.Owner.AddPasskeyAsync(_phone)).Read<ChangeOutcome>().WaitsUntil);
        await _shop.SellOkAsync(await _shop.AddBookAsync(stock: 100));
    }

    public ValueTask DisposeAsync() => _shop.DisposeAsync();

    [Fact]
    public async Task The_password_alone_opens_nothing()
    {
        var thief = _shop.Factory.CreateBrowser();
        Assert.Equal("passkey_needed", (await thief.SignInAsync(ShopFactory.OwnerEmail, ShopFactory.OwnerPassword)).ErrorCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await thief.SendAsync(HttpMethod.Get, "/api/products")).Status);

        Assert.Equal(HttpStatusCode.NoContent, (await thief.SignInAsync(_phone)).Status);
        Assert.Equal(HttpStatusCode.OK, (await thief.SendAsync(HttpMethod.Get, "/api/products")).Status);
    }

    [Fact]
    public async Task An_open_session_cannot_touch_anything_sensitive()
    {
        var session = await SignInAsync();
        _shop.Factory.Clock.Skip(Confirmation.Lifetime);
        var passkey = (await session.SendAsync(HttpMethod.Get, "/api/auth/passkeys")).Read<List<PasskeyResponse>>().Single();

        foreach (var attack in new Func<Task<Reply>>[]
        {
            () => session.SetRefundLimitAsync(null),
            () => session.SendAsync(HttpMethod.Put, "/api/security/notification-email", new { email = "thief@example.test" }),
            () => session.SendAsync(HttpMethod.Put, "/api/auth/password", new { password = "thief-password" }),
            () => session.SendAsync(HttpMethod.Post, "/api/auth/passkeys/start"),
            () => session.SendAsync(HttpMethod.Post, $"/api/auth/passkeys/{passkey.Id}/remove"),
            () => session.SendAsync(HttpMethod.Post, "/api/staff", new { email = "helper@example.test" }),
            () => session.SendAsync(HttpMethod.Post, "/api/roles", new { name = "Helper" }),
        })
        {
            Assert.Equal((HttpStatusCode.Forbidden, "confirmation_needed"), ((await attack()) is var r ? (r.Status, r.ErrorCode) : default));
        }

        // Knowing the password does not help either, because the account has a passkey.
        Assert.Equal("passkey_needed", (await session.ConfirmAsync()).ErrorCode);
        Assert.Equal("passkey_refused", (await session.ConfirmAsync(new SoftwareAuthenticator())).ErrorCode);
        Assert.Equal("confirmation_needed", (await session.SetRefundLimitAsync(null)).ErrorCode);
        Assert.DoesNotContain((await session.GetSecurityAsync()).Changes, c => c.Status == "Waiting");
    }

    /// <summary>Even with an unlocked device, there is a day to notice it, and the message leaves the shop.</summary>
    [Fact]
    public async Task A_sensitive_change_waits_a_day_and_the_link_in_the_message_stops_it()
    {
        var thief = await SignInAsync();
        await thief.SetRefundLimitAsync(1_000_000);
        var raised = (await thief.SetRefundLimitAsync(900_000_000)).Read<ChangeOutcome>();
        Assert.Equal(24, (raised.WaitsUntil!.Value - DateTimeOffset.UtcNow).TotalHours, 0.1);
        Assert.Equal("change_waiting", (await thief.SetRefundLimitAsync(null)).ErrorCode);
        await _shop.RunWorkerAsync();
        Assert.Equal(1_000_000, (await thief.GetSecurityAsync()).DailyRefundLimit);

        var mail = _shop.Factory.Mailbox.Mails.Single(m => m.CancelToken is not null);
        Assert.Equal(ShopFactory.OwnerEmail, mail.Recipient);
        Assert.Contains("from 1000000 VND to 900000000 VND", mail.Body);

        // The owner is locked out and uses the link without signing in. The thief is signed out everywhere.
        var owner = _shop.Factory.CreateBrowser();
        Task<Reply> CancelAsync(string? token) => owner.SendAsync(HttpMethod.Post, "/api/security/cancel-by-link", new { token });
        Assert.Equal(HttpStatusCode.NotFound, (await CancelAsync("guess")).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await CancelAsync(null)).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await CancelAsync(mail.CancelToken)).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await CancelAsync(mail.CancelToken)).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await thief.SendAsync(HttpMethod.Get, "/api/products")).Status);

        await MakeDueAsync();
        await _shop.RunWorkerAsync();
        var after = await (await SignInAsync()).GetSecurityAsync();
        Assert.Equal((1_000_000m, "Cancelled"), (after.DailyRefundLimit, after.Changes.Single(c => c.Summary.Contains("900000000")).Status));
        Assert.Equal(1, await _shop.CountAsync("audit_entries", "action = 'security.cancelled'"));
    }

    [Fact]
    public async Task A_change_that_nobody_stops_takes_effect_once_after_the_wait()
    {
        var owner = await SignInAsync();
        await owner.SetRefundLimitAsync(1_000_000);
        await owner.SetRefundLimitAsync(2_000_000);
        await MakeDueAsync();
        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(_shop.RunWorkerAsync)));

        Assert.Equal(2_000_000, (await owner.GetSecurityAsync()).DailyRefundLimit);
        Assert.Single(_shop.Factory.Mailbox.Mails, m => m.Subject.Contains("in effect") && m.Body.Contains("2000000"));
        var token = _shop.Factory.Mailbox.Mails.Single(m => m.CancelToken is not null).CancelToken;
        Assert.Equal("change_applied", (await owner.SendAsync(HttpMethod.Post, "/api/security/cancel-by-link", new { token })).ErrorCode);
    }

    /// <summary>Otherwise a thief would first redirect the warnings and then do the rest in silence.</summary>
    [Fact]
    public async Task The_old_address_hears_about_a_new_one_and_gets_the_messages_until_then()
    {
        var thief = await SignInAsync();
        var reply = await thief.SendAsync(HttpMethod.Put, "/api/security/notification-email", new { email = "thief@example.test" });
        Assert.NotNull(reply.Read<ChangeOutcome>().WaitsUntil);
        await thief.SetRefundLimitAsync(5);
        await _shop.RunWorkerAsync();
        Assert.All(_shop.Factory.Mailbox.Mails, m => Assert.Equal(ShopFactory.OwnerEmail, m.Recipient));

        await MakeDueAsync();
        await _shop.RunWorkerAsync();
        // Also the last word goes to the old address.
        Assert.All(_shop.Factory.Mailbox.Mails, m => Assert.Equal(ShopFactory.OwnerEmail, m.Recipient));
        Assert.Equal("thief@example.test", (await thief.GetSecurityAsync()).NotificationEmail);
    }

    [Fact]
    public async Task New_ways_to_sign_in_as_the_owner_wait_and_the_last_passkey_cannot_vanish_at_once()
    {
        var (thief, device) = (await SignInAsync(), new SoftwareAuthenticator());
        Assert.NotNull((await thief.AddPasskeyAsync(device, "Thief")).Read<ChangeOutcome>().WaitsUntil);
        Assert.NotNull((await thief.SendAsync(HttpMethod.Put, "/api/auth/password", new { password = "thief-password" })).Read<ChangeOutcome>().WaitsUntil);
        var passkey = (await thief.SendAsync(HttpMethod.Get, "/api/auth/passkeys")).Read<List<PasskeyResponse>>().Single();
        Assert.NotNull((await thief.SendAsync(HttpMethod.Post, $"/api/auth/passkeys/{passkey.Id}/remove")).Read<ChangeOutcome>().WaitsUntil);
        Assert.Equal("passkey_refused", (await _shop.Factory.CreateBrowser().SignInAsync(device)).ErrorCode);
        Assert.Equal("sign_in_failed", (await _shop.Factory.CreateBrowser().SignInAsync(ShopFactory.OwnerEmail, "thief-password")).ErrorCode);
        Assert.Equal(0, await _shop.CountAsync("pending_changes", "content::text LIKE '%thief-password%'"));

        // The real owner lets the first two through, for example because it was a new phone after all.
        await MakeDueAsync("kind <> 'LastOwnerPasskeyRemoved'");
        await _shop.RunWorkerAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.Factory.CreateBrowser().SignInAsync(device)).Status);
        Assert.Equal("passkey_needed", (await _shop.Factory.CreateBrowser().SignInAsync(ShopFactory.OwnerEmail, "thief-password")).ErrorCode);
        // Closed changes no longer hold what they were about.
        Assert.Equal(0, await _shop.CountAsync("pending_changes", "status <> 'Waiting' AND content <> '{}'"));
    }

    [Fact]
    public async Task Nothing_in_the_api_deletes_records_and_the_database_refuses_it()
    {
        var methods = _shop.Factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(e => !e.RoutePattern.RawText!.Contains("/mcp")).SelectMany(e => e.Metadata.GetRequiredMetadata<HttpMethodMetadata>().HttpMethods);
        Assert.DoesNotContain("DELETE", methods);
        foreach (var table in new[] { "orders", "payments", "refunds", "audit_entries", "pending_changes" })
        {
            await Assert.ThrowsAsync<Npgsql.PostgresException>(() => _shop.Database.ExecuteAsync($"DELETE FROM {table}"));
        }
    }

    /// <summary>The ceiling also holds for the owner, and refunds at the same moment cannot share the same room.</summary>
    [Fact]
    public async Task Refunds_stop_at_the_daily_limit()
    {
        var owner = await SignInAsync();
        await owner.SetRefundLimitAsync(200_000);
        var book = await _shop.AddBookAsync(stock: 10);
        // Two drawers, because refunds from one drawer take turns anyway.
        var drawers = new[] { _shop.ShiftId, await _shop.OpenShiftAsync("Second", 1_000_000) };
        var orders = new List<OrderResponse>();
        for (var i = 0; i < 4; i++)
        {
            var sale = await PricingTests.SellAsync(_shop, 80_000, new { lines = new[] { new { variantId = book, quantity = 1 } }, cashShiftId = drawers[0] });
            orders.Add(sale.Read<OrderResponse>());
        }

        Task<Reply> ReturnAsync(int order, int drawer) => _shop.PostAsync("/api/returns", new
        {
            id = Guid.NewGuid(), orderId = orders[order].Id, cashShiftId = drawers[drawer],
            lines = new[] { new { orderLineId = orders[order].Lines[0].Id, quantity = 1, condition = "Resellable" } },
        });
        Assert.Equal(HttpStatusCode.Created, (await ReturnAsync(0, 0)).Status);
        var replies = await _shop.Database.OverlapAsync("SELECT pg_advisory_xact_lock(hashtextextended('daily-refunds', 0))",
            () => ReturnAsync(1, 0), () => ReturnAsync(2, 1));

        Assert.Single(replies, r => r.Status == HttpStatusCode.Created);
        Assert.Contains("only 40000 of it is left", Assert.Single(replies, r => r.ErrorCode == "daily_refund_limit").Body);
        // Yesterday's refunds no longer count.
        await _shop.Database.ExecuteAsync(
            "ALTER TABLE refunds DISABLE TRIGGER append_only; UPDATE refunds SET created_at = now() - interval '25 hours'; ALTER TABLE refunds ENABLE TRIGGER append_only;");
        Assert.Equal(HttpStatusCode.Created, (await ReturnAsync(3, 0)).Status);
    }

    [Fact]
    public async Task A_message_that_cannot_be_sent_is_tried_again_and_never_lost()
    {
        var (owner, mailbox) = (await SignInAsync(), _shop.Factory.Mailbox);
        mailbox.IsBroken = true;
        await owner.SetRefundLimitAsync(5);
        await _shop.RunWorkerAsync();
        Assert.Empty(mailbox.Mails);
        mailbox.IsBroken = false;
        await _shop.RunWorkerAsync();
        Assert.Empty(mailbox.Mails);

        await _shop.Database.ExecuteAsync("UPDATE notifications SET next_attempt_at = now() WHERE sent_at IS NULL");
        await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => Task.Run(_shop.RunWorkerAsync)));
        Assert.Single(mailbox.Mails, m => m.Body.Contains("5 VND"));
        Assert.Contains((await owner.GetSecurityAsync()).Messages, m => m.SentAt is not null);
    }

    [Fact]
    public async Task Signing_out_everywhere_ends_every_other_session()
    {
        var (thief, owner) = (await SignInAsync(), await SignInAsync());
        Assert.Equal(HttpStatusCode.NoContent, (await owner.SendAsync(HttpMethod.Post, "/api/auth/end-other-sessions")).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await thief.SendAsync(HttpMethod.Get, "/api/products")).Status);
        Assert.Equal(HttpStatusCode.OK, (await owner.SendAsync(HttpMethod.Get, "/api/products")).Status);
    }

    [Fact]
    public async Task Sensitive_actions_are_in_the_audit_log_without_secrets()
    {
        var owner = await SignInAsync();
        await owner.SetRefundLimitAsync(7);
        var log = (await owner.SendAsync(HttpMethod.Get, "/api/audit-log")).Read<List<AuditEntryResponse>>();
        Assert.Contains(log, e => e.Action == "security.changed" && e.Summary.Contains("7 VND"));
        Assert.Contains(log, e => e.Action == "account.signed-in" && e.Summary.Contains("passkey"));
        Assert.Equal(0, await _shop.CountAsync("audit_entries", "coalesce(after::text, '') ~* 'password.?hash|publicKey'"));
    }

    private async Task<HttpClient> SignInAsync()
    {
        var client = _shop.Factory.CreateBrowser();
        Assert.Equal(HttpStatusCode.NoContent, (await client.SignInAsync(_phone)).Status);
        return client;
    }

    private Task MakeDueAsync(string where = "true") =>
        _shop.Database.ExecuteAsync($"UPDATE pending_changes SET effective_at = now() - interval '1 second' WHERE status = 'Waiting' AND {where}");
}
