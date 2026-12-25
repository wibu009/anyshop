using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Modules.Identity.Application.Abstractions;
using AnyShop.Modules.Identity.Application.Security;
using AnyShop.Modules.Identity.Domain.Sessions;
using AnyShop.Modules.Identity.Domain.Users;

namespace AnyShop.Modules.Identity.Application.Sessions;

/// <summary>Starts, renews and ends the session of the browser behind the current request.</summary>
internal sealed class SessionDesk(
    ISessionRepository sessions, IUserSession browser, SecurityMessages messages, ICurrentAccess currentAccess, IUnitOfWork unitOfWork, TimeProvider clock)
{
    /// <summary>After a sign-in. Always a new session, so nobody can prepare one for somebody else.</summary>
    /// <param name="how">For the message about a new device, for example "with the password".</param>
    /// <param name="confirmation">If the person has proved more than the password.</param>
    public async Task StartAsync(User user, string how, Confirmation? confirmation, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        if (await FindCurrentAsync(ct) is { } former)
        {
            former.End(now);
        }

        var device = browser.GetDevice();
        var hash = CancelTokens.Hash(device.Secret);
        // With the first password from the owner, every device is new.
        if (user is { IsSample: false, MustChangePassword: false } && !await sessions.IsKnownDeviceAsync(user.Id, hash, ct))
        {
            await messages.TellAsync(user, "A sign-in on a new device",
                $"{user.Email} signed in {how} on a device that this account has not used before: {device.Name}. "
                + "If it was you, there is nothing to do. If it was not you, open the page \"My account\", sign out everywhere else and choose a new password.", ct);
        }

        var session = Session.Start(user.Id, hash, device.Name, device.Address, user.SessionVersion, now);
        sessions.Add(session);
        await unitOfWork.SaveChangesAsync(ct);
        await browser.WriteAsync(user, session.Id, confirmation);
    }

    /// <summary>The same session with a new confirmation, or after all others have ended. Lock the account first.</summary>
    public async Task ContinueAsync(User user, Confirmation? confirmation, CancellationToken ct)
    {
        var session = await FindCurrentAsync(ct) ?? throw new InvalidOperationException("Nobody is signed in, so there is no session to renew.");
        session.Continue(user.SessionVersion);
        await unitOfWork.SaveChangesAsync(ct);
        await browser.WriteAsync(user, session.Id, confirmation);
    }

    public async Task EndAsync(CancellationToken ct)
    {
        if (await FindCurrentAsync(ct) is { } session)
        {
            session.End(clock.GetUtcNow());
            await unitOfWork.SaveChangesAsync(ct);
        }

        await browser.ForgetAsync();
    }

    private async Task<Session?> FindCurrentAsync(CancellationToken ct) =>
        currentAccess.Find()?.SessionId is { } id ? await sessions.FindAsync(id, ct) : null;
}
