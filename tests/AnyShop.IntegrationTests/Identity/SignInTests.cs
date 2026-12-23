using System.Net;
using AnyShop.Common.Application.Access;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Identity.Application.Passkeys.GetPasskeys;
using AnyShop.Modules.Identity.Application.Security;
using AnyShop.Modules.Identity.Domain.Users;

namespace AnyShop.IntegrationTests.Identity;

public sealed class SignInTests(Shop shop) : IClassFixture<Shop>
{
    [Fact]
    public async Task Too_many_wrong_passwords_stop_the_password_for_a_while()
    {
        await using var own = await Shop.StartAsync();
        var staff = await own.AddStaffAsync([]);
        var (thief, email) = (own.Factory.CreateBrowser(), staff.Account.Email);
        // At the same moment, so none of them may be missed.
        var tries = await Task.WhenAll(Enumerable.Range(0, User.MaxFailedSignIns).Select(i => Task.Run(() => thief.SignInAsync(email, $"guess-{i}"))));
        Assert.All(tries, t => Assert.Equal("sign_in_failed", t.ErrorCode));

        // Even the right one is refused now, with the same words, so the thief learns nothing.
        Assert.Equal(tries[0].Body.Split("traceId")[0], (await thief.SignInAsync(email, staff.Password)).Body.Split("traceId")[0]);
        await own.RunWorkerAsync();
        Assert.Contains(email, Assert.Single(own.Factory.Mailbox.Mails, m => m.Subject.Contains("wrong passwords")).Body);
        Assert.Contains(email, Assert.Single(own.Factory.Mailbox.Mails, m => m.Subject.Contains("new account")).Body);
        // An open session goes on working.
        Assert.Equal(HttpStatusCode.OK, (await staff.Client.SendAsync(HttpMethod.Get, "/api/products")).Status);

        own.Factory.Clock.Skip(User.LockTime);
        Assert.Equal(HttpStatusCode.NoContent, (await thief.SignInAsync(email, staff.Password)).Status);
    }

    [Fact]
    public async Task A_few_wrong_passwords_are_forgotten_after_a_right_one()
    {
        var staff = await shop.AddStaffAsync([]);
        var client = shop.Factory.CreateBrowser();
        for (var round = 0; round < 3; round++)
        {
            for (var i = 0; i < User.MaxFailedSignIns - 1; i++)
            {
                await client.SignInAsync(staff.Account.Email, "wrong");
            }

            Assert.Equal(HttpStatusCode.NoContent, (await client.SignInAsync(staff.Account.Email, staff.Password)).Status);
        }
    }

    [Fact]
    public async Task A_passkey_only_works_with_the_right_page_an_unlocked_device_and_once()
    {
        var (staff, device) = await AddStaffWithPasskeyAsync(new SoftwareAuthenticator());
        var client = shop.Factory.CreateBrowser();
        Assert.Equal(HttpStatusCode.NoContent, (await client.SignInAsync(device)).Status);

        device.IsUnlocked = false;
        Assert.Equal("passkey_refused", (await client.SignInAsync(device)).ErrorCode);
        device.IsUnlocked = true;

        // A captured answer cannot be used again, also if the passkey has no counter that would reveal it.
        var synced = new SoftwareAuthenticator { IsSynced = true };
        await AddStaffWithPasskeyAsync(synced);
        var (id, options) = await client.StartAsync("/api/auth/sign-in/passkey/start");
        var answer = new { challengeId = id, credential = synced.Get(options) };
        Assert.Equal(HttpStatusCode.NoContent, (await client.SendAsync(HttpMethod.Post, "/api/auth/sign-in/passkey/finish", answer)).Status);
        Assert.Equal("passkey_refused", (await client.SendAsync(HttpMethod.Post, "/api/auth/sign-in/passkey/finish", answer)).ErrorCode);

        // An answer counts only for the challenge it was made for, and only for a few minutes.
        var (first, firstOptions) = await client.StartAsync("/api/auth/sign-in/passkey/start");
        var (second, _) = await client.StartAsync("/api/auth/sign-in/passkey/start");
        var swapped = new { challengeId = second, credential = device.Get(firstOptions) };
        Assert.Equal("passkey_refused", (await client.SendAsync(HttpMethod.Post, "/api/auth/sign-in/passkey/finish", swapped)).ErrorCode);
        Assert.Equal("passkey_refused", (await client.SendAsync(
            HttpMethod.Post, "/api/auth/confirm", new { challengeId = first, credential = device.Get(firstOptions) })).ErrorCode);

        // A copy of the key falls behind the counter of the real one.
        device.SignCount = 0;
        Assert.Equal("passkey_refused", (await client.SignInAsync(device)).ErrorCode);
        Assert.NotNull(staff.Account);
    }

    [Fact]
    public async Task A_fake_shop_on_another_address_gets_nothing()
    {
        var staff = await shop.AddStaffAsync([]);
        await staff.Client.ConfirmAsync(staff.Password);
        Assert.Equal("passkey_refused", (await staff.Client.AddPasskeyAsync(new SoftwareAuthenticator { Origin = "https://anysh0p.example" })).ErrorCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("{}")]
    [InlineData("[1]")]
    [InlineData("not json")]
    [InlineData("""{"id":"AA","rawId":"AA","type":"public-key","clientExtensionResults":{},"response":{"clientDataJSON":"AA","authenticatorData":"AA","signature":"AA"}}""")]
    public async Task Nonsense_instead_of_a_passkey_is_refused_and_not_an_error(string? credential)
    {
        var client = shop.Factory.CreateBrowser();
        var (id, _) = await client.StartAsync("/api/auth/sign-in/passkey/start");
        Assert.Equal("passkey_refused", (await client.SendAsync(HttpMethod.Post, "/api/auth/sign-in/passkey/finish", new { challengeId = id, credential })).ErrorCode);
        await shop.Owner.ConfirmAsync();
        (id, _) = await shop.Owner.StartAsync("/api/auth/passkeys/start");
        Assert.Equal("passkey_refused", (await shop.PostAsync("/api/auth/passkeys", new { challengeId = id, credential, name = "X" })).ErrorCode);
    }

    [Fact]
    public async Task Staff_manage_their_own_passkeys_and_nobody_elses()
    {
        var (staff, device) = await AddStaffWithPasskeyAsync(new SoftwareAuthenticator());
        var (other, _) = await AddStaffWithPasskeyAsync(new SoftwareAuthenticator());
        var foreign = (await other.Client.SendAsync(HttpMethod.Get, "/api/auth/passkeys")).Read<List<PasskeyResponse>>().Single();
        Assert.Equal(HttpStatusCode.NotFound, (await staff.Client.SendAsync(HttpMethod.Post, $"/api/auth/passkeys/{foreign.Id}/remove")).Status);
        Assert.Equal("passkey_refused", (await staff.Client.AddPasskeyAsync(device)).ErrorCode);

        // Someone else's device cannot confirm for this account.
        shop.Factory.Clock.Skip(Confirmation.Lifetime);
        Assert.Equal("confirmation_needed", (await staff.Client.SendAsync(HttpMethod.Post, "/api/auth/passkeys/start")).ErrorCode);
        Assert.Equal(HttpStatusCode.NoContent, (await staff.Client.ConfirmAsync(device)).Status);

        var own = (await staff.Client.SendAsync(HttpMethod.Get, "/api/auth/passkeys")).Read<List<PasskeyResponse>>().Single();
        Assert.Null((await staff.Client.SendAsync(HttpMethod.Post, $"/api/auth/passkeys/{own.Id}/remove")).Read<ChangeOutcome>().WaitsUntil);
        Assert.Equal("passkey_refused", (await shop.Factory.CreateBrowser().SignInAsync(device)).ErrorCode);
        Assert.Equal(HttpStatusCode.NoContent, (await shop.Factory.CreateBrowser().SignInAsync(staff.Account.Email, staff.Password)).Status);
    }

    [Fact]
    public async Task A_security_limit_needs_a_passkey_and_not_only_a_password()
    {
        await using var own = await Shop.StartAsync();
        await own.Owner.ConfirmAsync();
        Assert.Equal("passkey_missing", (await own.Owner.SetRefundLimitAsync(5)).ErrorCode);
        await own.Owner.AddPasskeyAsync(new SoftwareAuthenticator());
        Assert.Null((await own.Owner.SetRefundLimitAsync(5)).Read<ChangeOutcome>().WaitsUntil);
        // Nothing was sold yet, so there is no wait in either direction.
        Assert.Null((await own.Owner.SetRefundLimitAsync(null)).Read<ChangeOutcome>().WaitsUntil);
    }

    private async Task<(StaffMember Staff, SoftwareAuthenticator Device)> AddStaffWithPasskeyAsync(SoftwareAuthenticator device)
    {
        var staff = await shop.AddStaffAsync([]);
        await staff.Client.ConfirmAsync(staff.Password);
        var added = await staff.Client.AddPasskeyAsync(device);
        Assert.True(added.Status == HttpStatusCode.OK, added.Body);
        return (staff, device);
    }
}
