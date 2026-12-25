using System.Net;
using AnyShop.Common.Application.Access;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Identity.Application.Authenticators.AddAuthenticator;
using AnyShop.Modules.Identity.Application.Authenticators.StartAuthenticator;
using AnyShop.Modules.Identity.Application.Security;
using AnyShop.Modules.Identity.Application.Sessions.GetSessions;
using AnyShop.Modules.Identity.Application.Users;
using AnyShop.Modules.Identity.Domain.Sessions;
using AnyShop.Modules.Identity.Domain.Users;

namespace AnyShop.IntegrationTests.Identity;

/// <summary>Authenticator apps, recovery codes, and the devices on which an account is signed in.</summary>
public sealed class SecondStepTests : IAsyncLifetime
{
    private Shop _shop = null!;

    public async ValueTask InitializeAsync() => _shop = await Shop.StartAsync();

    public ValueTask DisposeAsync() => _shop.DisposeAsync();

    /// <summary>The examples in appendix B of the RFC, so the app of the tests is a real one.</summary>
    [Theory]
    [InlineData(59, "287082")]
    [InlineData(1111111109, "081804")]
    [InlineData(2000000000, "279037")]
    [InlineData(20000000000, "353130")]
    public void The_app_of_these_tests_follows_the_standard(long seconds, string code) =>
        Assert.Equal(code, AuthenticatorApp.CodeAt("12345678901234567890"u8.ToArray(), seconds));

    [Fact]
    public async Task After_the_password_comes_a_code_that_counts_once()
    {
        var staff = await _shop.AddStaffAsync([Permission.Sell]);
        var (app, _) = await SetUpAsync(staff.Client, staff.Password);
        Assert.Equal("code_needed", (await SignInAsync(staff, null)).Reply.ErrorCode);
        Assert.Contains("\"code\"", (await SignInAsync(staff, "000000")).Reply.Body);
        // The code that finished the setup was seen on two screens already.
        Assert.Contains("already used", (await SignInAsync(staff, app.LastCode)).Reply.Body);

        _shop.Factory.Clock.Skip(TimeSpan.FromSeconds(60));
        var code = app.Code();
        // The same code from two browsers at the same moment, for example from somebody who looked over the shoulder.
        var replies = await _shop.Database.OverlapAsync($"SELECT 1 FROM users WHERE id = '{staff.Account.Id}' FOR UPDATE",
            async () => (await SignInAsync(staff, code)).Reply, async () => (await SignInAsync(staff, code)).Reply);
        Assert.Single(replies, r => r.Status == HttpStatusCode.NoContent);
        Assert.Single(replies, r => r.Status == HttpStatusCode.BadRequest);

        // A clock that is a little wrong is no reason to stay outside, but an old code is.
        _shop.Factory.Clock.Skip(TimeSpan.FromSeconds(120));
        Assert.Equal(HttpStatusCode.BadRequest, (await SignInAsync(staff, app.Code(later: -2))).Reply.Status);
        // On a busy machine a code of the last half minute would be too old before the server reads it.
        _shop.Factory.Clock.SkipToNext(TimeSpan.FromSeconds(30));
        Assert.Equal(HttpStatusCode.NoContent, (await SignInAsync(staff, app.Code(later: -1))).Reply.Status);
        Assert.Equal(HttpStatusCode.NoContent, (await SignInAsync(staff, app.Code(later: 1))).Reply.Status);
        Assert.Equal(0, await _shop.CountAsync("authenticators", $"sealed_key LIKE '%{app.Code()}%' OR recovery_code_hashes::text LIKE '%-%'"));
    }

    [Fact]
    public async Task Nobody_can_try_a_long_list_of_codes()
    {
        var staff = await _shop.AddStaffAsync([]);
        var (app, _) = await SetUpAsync(staff.Client, staff.Password);
        _shop.Factory.Clock.Skip(TimeSpan.FromSeconds(60));
        for (var i = 0; i < User.MaxFailedSignIns; i++)
        {
            // The password alone in between must not forget the wrong codes.
            Assert.Equal("code_needed", (await SignInAsync(staff, "")).Reply.ErrorCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await SignInAsync(staff, "abc123")).Reply.Status);
        }

        Assert.Equal("sign_in_failed", (await SignInAsync(staff, app.Code())).Reply.ErrorCode);
        await _shop.RunWorkerAsync();
        Assert.Contains(staff.Account.Email, Assert.Single(_shop.Factory.Mailbox.Mails, m => m.Subject.Contains("knows a password")).Body);
        // The next lock lasts twice as long, or patience would find a code some day.
        _shop.Factory.Clock.Skip(User.LockTime);
        for (var i = 0; i < User.MaxFailedSignIns; i++)
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await SignInAsync(staff, "abc123")).Reply.Status);
        }

        _shop.Factory.Clock.Skip(User.LockTime);
        Assert.Equal("sign_in_failed", (await SignInAsync(staff, app.Code())).Reply.ErrorCode);
        _shop.Factory.Clock.Skip(User.LockTime);
        Assert.Equal(HttpStatusCode.NoContent, (await SignInAsync(staff, app.Code())).Reply.Status);
    }

    [Fact]
    public async Task A_recovery_code_replaces_a_lost_phone_once()
    {
        var staff = await _shop.AddStaffAsync([]);
        var (_, codes) = await SetUpAsync(staff.Client, staff.Password);
        Assert.Equal(10, codes.Distinct().Count());
        Assert.Equal(HttpStatusCode.NoContent, (await SignInAsync(staff, codes[0].ToLowerInvariant().Replace('-', ' '))).Reply.Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await SignInAsync(staff, codes[0])).Reply.Status);

        var (reply, browser) = await SignInAsync(staff, codes[1]);
        Assert.Equal(HttpStatusCode.NoContent, reply.Status);
        Assert.Equal(8, (await MeAsync(browser)).Authenticator!.RecoveryCodesLeft);
        await _shop.RunWorkerAsync();
        Assert.Equal(2, _shop.Factory.Mailbox.Mails.Count(m => m.Subject.Contains("recovery code") && m.Recipient == staff.Account.Email));

        // The new phone replaces the old one, and the old codes are worth nothing.
        var (app, _) = await SetUpAsync(browser, password: null);
        Assert.Equal(HttpStatusCode.BadRequest, (await SignInAsync(staff, codes[2])).Reply.Status);
        _shop.Factory.Clock.Skip(TimeSpan.FromSeconds(60));
        Assert.Equal(HttpStatusCode.NoContent, (await SignInAsync(staff, app.Code())).Reply.Status);
    }

    [Fact]
    public async Task One_recovery_code_does_not_open_two_browsers()
    {
        var staff = await _shop.AddStaffAsync([]);
        var (_, codes) = await SetUpAsync(staff.Client, staff.Password);
        var replies = await _shop.Database.OverlapAsync($"SELECT 1 FROM users WHERE id = '{staff.Account.Id}' FOR UPDATE",
            async () => (await SignInAsync(staff, codes[0])).Reply, async () => (await SignInAsync(staff, codes[0])).Reply);
        Assert.Single(replies, r => r.Status == HttpStatusCode.NoContent);
        Assert.Single(replies, r => r.Status == HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task A_sensitive_change_asks_for_the_password_and_a_code()
    {
        var staff = await _shop.AddStaffAsync([]);
        var (app, codes) = await SetUpAsync(staff.Client, staff.Password);
        _shop.Factory.Clock.Skip(Confirmation.Lifetime);
        Task<Reply> ConfirmAsync(string password, string? code) => staff.Client.SendAsync(HttpMethod.Post, "/api/auth/confirm", new { password, code });
        Assert.Equal("code_needed", (await ConfirmAsync(staff.Password, null)).ErrorCode);
        Assert.Contains("password is wrong", (await ConfirmAsync("guess", app.Code())).Body);
        Assert.Contains("\"code\"", (await ConfirmAsync(staff.Password, "123")).Body);
        Assert.Equal("confirmation_needed", (await staff.Client.SendAsync(HttpMethod.Post, "/api/auth/authenticator/remove")).ErrorCode);
        Assert.Equal(HttpStatusCode.NoContent, (await ConfirmAsync(staff.Password, app.Code())).Status);
        // Without the phone, a recovery code does it, and the person hears about it.
        Assert.Equal(HttpStatusCode.NoContent, (await ConfirmAsync(staff.Password, codes[0])).Status);
        await _shop.RunWorkerAsync();
        Assert.Single(_shop.Factory.Mailbox.Mails, m => m.Subject.Contains("recovery code") && m.Recipient == staff.Account.Email);
        Assert.Single(_shop.Factory.Mailbox.Mails, m => m.Subject.Contains("app was added") && m.Recipient == staff.Account.Email);
        await _shop.Owner.ConfirmAsync();
        Assert.DoesNotContain((await _shop.Owner.GetSecurityAsync()).Messages, m => m.Subject.Contains("recovery code"));

        Assert.True((await staff.Client.SendAsync(HttpMethod.Post, "/api/auth/authenticator/remove")).Read<ChangeOutcome>().IsApplied);
        Assert.Equal(HttpStatusCode.NoContent, (await SignInAsync(staff, null)).Reply.Status);
    }

    [Fact]
    public async Task With_a_passkey_the_app_opens_the_account_but_confirms_nothing()
    {
        var staff = await _shop.AddStaffAsync([]);
        var (app, _) = await SetUpAsync(staff.Client, staff.Password);
        Assert.Equal(HttpStatusCode.OK, (await staff.Client.AddPasskeyAsync(new SoftwareAuthenticator())).Status);
        _shop.Factory.Clock.Skip(TimeSpan.FromSeconds(60));
        var (reply, browser) = await SignInAsync(staff, app.Code());
        Assert.Equal(HttpStatusCode.NoContent, reply.Status);
        Assert.Equal("confirmation_needed", (await browser.SendAsync(HttpMethod.Post, "/api/auth/authenticator/remove")).ErrorCode);
        Assert.Equal("passkey_needed", (await browser.ConfirmAsync(staff.Password)).ErrorCode);
    }

    [Fact]
    public async Task A_role_can_ask_for_a_second_step()
    {
        var staff = await _shop.AddStaffAsync([Permission.Sell]);
        var role = new { name = $"Strict {Guid.NewGuid():N}", permissions = new[] { Permission.Sell }, maxDiscountPercent = 0, needsSecondStep = true };
        Assert.Equal(HttpStatusCode.OK, (await _shop.Owner.SendAsync(HttpMethod.Put, $"/api/roles/{staff.Account.RoleId}", role)).Status);

        var me = await MeAsync(staff.Client);
        Assert.True(me is { MustAddSecondStep: true, Permissions.Count: 0, LocationIds.Count: 0 });
        Assert.Equal(HttpStatusCode.Forbidden, (await staff.Client.SendAsync(HttpMethod.Get, "/api/orders")).Status);
        await SetUpAsync(staff.Client, staff.Password);
        Assert.True(await MeAsync(staff.Client) is { MustAddSecondStep: false, Permissions.Count: 1 });

        // Without it, the same page again. Also after the owner helped with a new password.
        await _shop.Owner.ConfirmAsync();
        Assert.Equal(HttpStatusCode.OK, (await _shop.PostAsync($"/api/staff/{staff.Account.Id}/reset", new { password = "temporary-password" })).Status);
        var browser = _shop.Factory.CreateBrowser();
        Assert.Equal(HttpStatusCode.NoContent, (await browser.SignInAsync(staff.Account.Email, "temporary-password")).Status);
        Assert.True(await MeAsync(browser) is { MustChangePassword: true, MustAddSecondStep: true, Authenticator: null });
    }

    /// <summary>Otherwise a thief at an open computer of the owner would lock the owner out.</summary>
    [Fact]
    public async Task The_app_of_the_owner_waits_like_every_new_way_to_sign_in()
    {
        await _shop.SellOkAsync(await _shop.AddBookAsync(stock: 5));
        await _shop.Owner.ConfirmAsync();
        var setup = (await _shop.Owner.SendAsync(HttpMethod.Post, "/api/auth/authenticator/start")).Read<AuthenticatorSetup>();
        var app = new AuthenticatorApp(setup.Key, _shop.Factory.Clock);
        var added = (await _shop.Owner.SendAsync(HttpMethod.Post, "/api/auth/authenticator", new { code = app.Code() })).Read<AddedAuthenticator>();
        Assert.NotNull(added.WaitsUntil);
        Assert.Equal(0, await _shop.CountAsync("pending_changes", $"content::text LIKE '%{setup.Key}%' OR content::text LIKE '%{added.RecoveryCodes[0]}%'"));
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.Factory.CreateBrowser().SignInAsync(ShopFactory.OwnerEmail, ShopFactory.OwnerPassword)).Status);

        await _shop.RunWorkerAsync();
        _shop.Factory.Clock.Skip(TimeSpan.FromHours(25));
        await _shop.RunWorkerAsync();
        var browser = _shop.Factory.CreateBrowser();
        Assert.Equal("code_needed", (await browser.SignInAsync(ShopFactory.OwnerEmail, ShopFactory.OwnerPassword)).ErrorCode);
        Assert.Equal(HttpStatusCode.NoContent, (await browser.SendAsync(HttpMethod.Post, "/api/auth/sign-in",
            new { email = ShopFactory.OwnerEmail, password = ShopFactory.OwnerPassword, code = app.Code() })).Status);
        // And without a passkey, taking it away waits as well.
        Assert.NotNull((await browser.SendAsync(HttpMethod.Post, "/api/auth/authenticator/remove")).Read<ChangeOutcome>().WaitsUntil);

        // A new phone in the meantime. The old wish to remove the lost one must not remove the new one.
        await browser.SendAsync(HttpMethod.Post, "/api/auth/confirm", new { password = ShopFactory.OwnerPassword, code = added.RecoveryCodes[0] });
        var next = new AuthenticatorApp((await browser.SendAsync(HttpMethod.Post, "/api/auth/authenticator/start")).Read<AuthenticatorSetup>().Key, _shop.Factory.Clock);
        Assert.Equal(HttpStatusCode.OK, (await browser.SendAsync(HttpMethod.Post, "/api/auth/authenticator", new { code = next.Code() })).Status);
        await _shop.RunWorkerAsync();
        await _shop.Database.ExecuteAsync(
            "UPDATE pending_changes SET effective_at = requested_at + CASE kind WHEN 'OwnerAuthenticatorAdded' THEN interval '1 hour' ELSE interval '3 hours' END WHERE status = 'Waiting'");
        _shop.Factory.Clock.Skip(TimeSpan.FromHours(4));
        await _shop.RunWorkerAsync();
        Assert.Equal(0, await _shop.CountAsync("pending_changes", "status = 'Waiting'"));
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.Factory.CreateBrowser().SendAsync(HttpMethod.Post, "/api/auth/sign-in",
            new { email = ShopFactory.OwnerEmail, password = ShopFactory.OwnerPassword, code = next.Code() })).Status);
    }

    /// <summary>The worker puts a new app in place while somebody uses a recovery code of the old one.</summary>
    [Fact]
    public async Task A_sign_in_does_not_bring_the_old_app_back()
    {
        await _shop.Owner.ConfirmAsync();
        var (_, old) = await SetUpAsync(_shop.Owner, password: null);
        await _shop.SellOkAsync(await _shop.AddBookAsync(stock: 5));
        var setup = (await _shop.Owner.SendAsync(HttpMethod.Post, "/api/auth/authenticator/start")).Read<AuthenticatorSetup>();
        var added = (await _shop.Owner.SendAsync(HttpMethod.Post, "/api/auth/authenticator",
            new { code = new AuthenticatorApp(setup.Key, _shop.Factory.Clock).Code() })).Read<AddedAuthenticator>();
        await _shop.RunWorkerAsync();
        _shop.Factory.Clock.Skip(TimeSpan.FromHours(25));
        Task<Reply> SignInAsync(string code) => _shop.Factory.CreateBrowser().SendAsync(HttpMethod.Post, "/api/auth/sign-in",
            new { email = ShopFactory.OwnerEmail, password = ShopFactory.OwnerPassword, code });
        // The worker comes first and is in the middle of its change when the sign-in begins.
        var replies = await _shop.Database.OverlapInOrderAsync("SELECT 1 FROM authenticators FOR UPDATE",
            async () =>
            {
                await _shop.RunWorkerAsync();
                return await _shop.Factory.CreateBrowser().SendAsync(HttpMethod.Get, "/api/web-shop/front");
            },
            () => SignInAsync(old[0]));
        Assert.DoesNotContain(replies, r => (int)r.Status >= 500);
        Assert.Equal(HttpStatusCode.BadRequest, (await SignInAsync(old[1])).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await SignInAsync(added.RecoveryCodes[0])).Status);
    }

    [Fact]
    public async Task A_new_key_of_the_server_leaves_the_recovery_codes()
    {
        var staff = await _shop.AddStaffAsync([]);
        var (app, codes) = await SetUpAsync(staff.Client, staff.Password);
        await using var moved = new ShopFactory(_shop.Database.ConnectionString)
        {
            Settings = new() { ["Secrets:Key"] = Convert.ToBase64String([.. Enumerable.Repeat((byte)7, 32)]) },
        };
        Task<Reply> SignInAsync(string code) => moved.CreateBrowser().SendAsync(HttpMethod.Post, "/api/auth/sign-in",
            new { email = staff.Account.Email, password = staff.Password, code });
        for (var i = 0; i < User.MaxFailedSignIns + 1; i++)
        {
            Assert.Equal("code_unreadable", (await SignInAsync(app.Code(later: 1))).ErrorCode);
        }

        Assert.Equal(HttpStatusCode.NoContent, (await SignInAsync(codes[0])).Status);
    }

    [Fact]
    public async Task An_open_page_alone_does_not_keep_somebody_signed_in()
    {
        var staff = await _shop.AddStaffAsync([]);
        staff.Client.DefaultRequestHeaders.Add("X-Idle", "1");
        for (var hour = 0; hour < 11; hour++)
        {
            _shop.Factory.Clock.Skip(TimeSpan.FromHours(1));
            Assert.Equal(HttpStatusCode.OK, (await staff.Client.SendAsync(HttpMethod.Get, "/api/auth/me")).Status);
        }

        _shop.Factory.Clock.Skip(TimeSpan.FromHours(1));
        Assert.Equal(HttpStatusCode.Unauthorized, (await staff.Client.SendAsync(HttpMethod.Get, "/api/auth/me")).Status);
    }

    [Fact]
    public async Task A_key_that_was_never_confirmed_or_is_too_old_changes_nothing()
    {
        var staff = await _shop.AddStaffAsync([]);
        await staff.Client.ConfirmAsync(staff.Password);
        Task<Reply> AddAsync(string code) => staff.Client.SendAsync(HttpMethod.Post, "/api/auth/authenticator", new { code });
        Assert.Equal("setup_expired", (await AddAsync("123456")).ErrorCode);
        var setup = (await staff.Client.SendAsync(HttpMethod.Post, "/api/auth/authenticator/start")).Read<AuthenticatorSetup>();
        Assert.Contains($"secret={setup.Key}&", setup.Address);
        Assert.Equal(HttpStatusCode.BadRequest, (await AddAsync("12345")).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await SignInAsync(staff, null)).Reply.Status);
        _shop.Factory.Clock.Skip(TimeSpan.FromMinutes(16));
        await staff.Client.ConfirmAsync(staff.Password);
        Assert.Equal("setup_expired", (await AddAsync(new AuthenticatorApp(setup.Key, _shop.Factory.Clock).Code())).ErrorCode);
    }

    [Fact]
    public async Task People_see_where_they_are_signed_in_and_end_one_device()
    {
        var (staff, stranger) = (await _shop.AddStaffAsync([]), await _shop.AddStaffAsync([]));
        var phone = _shop.Factory.CreateBrowser();
        phone.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Linux; Android 15; K) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/140.0.0.0 Mobile Safari/537.36");
        await phone.SignInAsync(staff.Account.Email, staff.Password);
        var sessions = await SessionsAsync(staff.Client);
        Assert.Equal((true, 2), (sessions[0].IsCurrent, sessions.Count));
        Assert.Equal("Chrome on Android", sessions[1].Device);

        Assert.Equal(HttpStatusCode.NotFound, (await stranger.Client.SendAsync(HttpMethod.Post, $"/api/auth/sessions/{sessions[1].Id}/end")).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await staff.Client.SendAsync(HttpMethod.Post, $"/api/auth/sessions/{sessions[1].Id}/end")).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await phone.SendAsync(HttpMethod.Get, "/api/products")).Status);
        Assert.Single(await SessionsAsync(staff.Client));
    }

    /// <summary>A request that was allowed a moment ago must not carry on what has just been ended.</summary>
    [Fact]
    public async Task An_ended_session_cannot_renew_itself()
    {
        var staff = await _shop.AddStaffAsync([]);
        var (_, thief) = await SignInAsync(staff, null);
        var id = (await SessionsAsync(thief)).Single(s => s.IsCurrent).Id;
        var replies = await _shop.Database.OverlapAsync(
            $"SELECT 1 FROM users WHERE id = '{staff.Account.Id}' FOR UPDATE; UPDATE sessions SET ended_at = now() WHERE id = '{id}'",
            () => thief.SendAsync(HttpMethod.Post, "/api/auth/end-other-sessions"));
        Assert.Equal("session_ended", Assert.Single(replies).ErrorCode);
        Assert.Equal(HttpStatusCode.OK, (await staff.Client.SendAsync(HttpMethod.Get, "/api/products")).Status);
    }

    [Fact]
    public async Task Signing_out_also_ends_a_copy_of_the_cookie()
    {
        var staff = await _shop.AddStaffAsync([]);
        var signedIn = (await _shop.Factory.CreateBrowser().PostAsync("/api/auth/sign-in",
            System.Net.Http.Json.JsonContent.Create(new { email = staff.Account.Email, password = staff.Password }), TestContext.Current.CancellationToken));
        var cookie = string.Join("; ", signedIn.Headers.GetValues("Set-Cookie").Select(c => c.Split(';')[0]));
        async Task<HttpStatusCode> SendAsync(HttpMethod method, string path)
        {
            using var client = _shop.Factory.CreateClient(new() { BaseAddress = new Uri("https://localhost"), HandleCookies = false });
            client.DefaultRequestHeaders.Add("Cookie", cookie);
            return (await client.SendAsync(method, path)).Status;
        }

        Assert.Equal(HttpStatusCode.OK, await SendAsync(HttpMethod.Get, "/api/products"));
        Assert.Equal(HttpStatusCode.NoContent, await SendAsync(HttpMethod.Post, "/api/auth/sign-out"));
        Assert.Equal(HttpStatusCode.Unauthorized, await SendAsync(HttpMethod.Get, "/api/products"));
    }

    [Fact]
    public async Task A_session_ends_after_a_month_however_busy_it_is()
    {
        var staff = await _shop.AddStaffAsync([]);
        for (var half = 0; half < 59; half++)
        {
            _shop.Factory.Clock.Skip(TimeSpan.FromHours(12) - TimeSpan.FromMinutes(1));
            Assert.Equal(HttpStatusCode.OK, (await staff.Client.SendAsync(HttpMethod.Get, "/api/products")).Status);
        }

        // Also a renewed one: it does not become younger.
        await staff.Client.SendAsync(HttpMethod.Post, "/api/auth/end-other-sessions");
        _shop.Factory.Clock.Skip(TimeSpan.FromHours(6));
        Assert.Equal(HttpStatusCode.OK, (await staff.Client.SendAsync(HttpMethod.Get, "/api/products")).Status);
        _shop.Factory.Clock.Skip(TimeSpan.FromHours(7));
        Assert.Equal(HttpStatusCode.Unauthorized, (await staff.Client.SendAsync(HttpMethod.Get, "/api/products")).Status);
    }

    [Fact]
    public async Task Only_a_new_device_is_worth_a_message()
    {
        var staff = await _shop.AddStaffAsync([]);
        var known = _shop.Factory.CreateBrowser();
        await known.SignInAsync(staff.Account.Email, staff.Password);
        await known.SendAsync(HttpMethod.Post, "/api/auth/sign-out");
        await known.SignInAsync(staff.Account.Email, staff.Password);
        await _shop.RunWorkerAsync();
        Assert.Single(_shop.Factory.Mailbox.Mails, m => m.Subject.Contains("new device") && m.Recipient == staff.Account.Email);

        // After a long time, nobody remembers a device. So also a stranger in a forgotten account is worth a message.
        _shop.Factory.Clock.Skip(Session.Remembered + TimeSpan.FromDays(1));
        await _shop.RunWorkerAsync();
        Assert.Equal(0, await _shop.CountAsync("sessions"));
        await _shop.Factory.CreateBrowser().SignInAsync(staff.Account.Email, staff.Password);
        await _shop.RunWorkerAsync();
        Assert.Equal(2, _shop.Factory.Mailbox.Mails.Count(m => m.Subject.Contains("new device") && m.Recipient == staff.Account.Email));
    }

    [Fact]
    public async Task A_password_that_everybody_tries_first_is_refused()
    {
        var staff = await _shop.AddStaffAsync([]);
        await staff.Client.ConfirmAsync(staff.Password);
        foreach (var bad in new[] { "password123", "Manchester1!", "2026Dragon!!!", "P@ssw0rd123", "Matkhau2026!", "hanoi12345", "anyshop2026", "aaaaaaaaaaaaaaa", "1234567890", $"{staff.Account.Name}-secret", "short" })
        {
            var reply = await staff.Client.SendAsync(HttpMethod.Put, "/api/auth/password", new { password = bad });
            Assert.True(reply.Status == HttpStatusCode.BadRequest && reply.Body.Contains("\"password\""), $"{bad}: {reply.Body}");
        }

        Assert.Equal(HttpStatusCode.OK, (await staff.Client.SendAsync(HttpMethod.Put, "/api/auth/password", new { password = "river lamp cousin seven" })).Status);
    }

    /// <summary>The session is confirmed, or the password does it now.</summary>
    private async Task<(AuthenticatorApp App, IReadOnlyList<string> Codes)> SetUpAsync(HttpClient client, string? password)
    {
        if (password is not null)
        {
            Assert.Equal(HttpStatusCode.NoContent, (await client.ConfirmAsync(password)).Status);
        }

        var started = await client.SendAsync(HttpMethod.Post, "/api/auth/authenticator/start");
        Assert.True(started.Status == HttpStatusCode.OK, started.Body);
        var app = new AuthenticatorApp(started.Read<AuthenticatorSetup>().Key, _shop.Factory.Clock);
        var added = await client.SendAsync(HttpMethod.Post, "/api/auth/authenticator", new { code = app.Code() });
        Assert.True(added.Status == HttpStatusCode.OK, added.Body);
        return (app, added.Read<AddedAuthenticator>().RecoveryCodes);
    }

    private async Task<(Reply Reply, HttpClient Browser)> SignInAsync(StaffMember staff, string? code)
    {
        var browser = _shop.Factory.CreateBrowser();
        return (await browser.SendAsync(HttpMethod.Post, "/api/auth/sign-in", new { email = staff.Account.Email, password = staff.Password, code }), browser);
    }

    private static async Task<UserResponse> MeAsync(HttpClient client) => (await client.SendAsync(HttpMethod.Get, "/api/auth/me")).Read<UserResponse>();

    private static async Task<IReadOnlyList<SessionResponse>> SessionsAsync(HttpClient client) =>
        (await client.SendAsync(HttpMethod.Get, "/api/auth/sessions")).Read<List<SessionResponse>>();
}
