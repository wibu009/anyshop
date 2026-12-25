using System.Security.Claims;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Modules.Identity.Application.Accounts;
using AnyShop.Modules.Identity.Domain.Authenticators;
using AnyShop.Modules.Identity.Domain.Passkeys;
using AnyShop.Modules.Identity.Domain.Roles;
using AnyShop.Modules.Identity.Domain.Sessions;
using AnyShop.Modules.Identity.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Identity.Infrastructure.Authentication;

/// <summary>
/// Looks up what an account may do. It runs on every request, so closing an account, changing a role or ending the
/// sessions works at once.
/// </summary>
internal sealed class AccessLoader(IReadDb db, ISessionRepository sessions, IdentitySettings settings, TimeProvider clock)
{
    /// <summary>A click does not have to write into the database every time.</summary>
    private static readonly TimeSpan BetweenNotes = TimeSpan.FromMinutes(5);

    /// <param name="isIdle">Nobody clicks. The page only looks for news by itself.</param>
    /// <returns>Null if the session is no longer valid.</returns>
    public async Task<Access?> LoadAsync(ClaimsPrincipal? session, string? address, bool isIdle, CancellationToken ct)
    {
        var (id, sessionId, now) = (session.GetUserId(), session.GetSessionId(), clock.GetUtcNow());
        var found = await db.Query<User>().Where(u => u.Id == id)
            .Select(u => new
            {
                User = u, Role = db.Query<Role>().FirstOrDefault(r => r.Id == u.RoleId), HasPasskey = db.Query<Passkey>().Any(p => p.UserId == u.Id),
                HasAuthenticator = db.Query<Authenticator>().Any(a => a.UserId == u.Id),
                Session = db.Query<Session>().FirstOrDefault(s => s.Id == sessionId && s.UserId == u.Id),
            })
            .SingleOrDefaultAsync(ct);
        if (found is null || found.User.IsDisabled || !settings.Allows(found.User.IsSample) || session.GetSessionVersion() != found.User.SessionVersion
            || found.Session is not { EndedAt: null } open || now >= open.CreatedAt + Session.Longest)
        {
            return null;
        }

        if (!isIdle && now >= open.LastUsedAt + BetweenNotes)
        {
            await sessions.TouchAsync(open.Id, address, now, ct);
        }

        var (user, role, confirmation) = (found.User, found.Role, session.GetConfirmation());
        if (user.IsOwner)
        {
            return Access.ForOwner(user.ToActor(), found.HasPasskey, confirmation, user.SessionVersion, open.Id);
        }

        if (role is null)
        {
            return null;
        }

        // Until the password from the owner is replaced and the second step is there, the account can do nothing else.
        var missesSecondStep = role.NeedsSecondStep && !found.HasPasskey && !found.HasAuthenticator;
        var isClosed = user.MustChangePassword || missesSecondStep;
        var permissions = isClosed
            ? []
            : role.Permissions.Where(name => Enum.IsDefined(typeof(Permission), name)).Select(Enum.Parse<Permission>).ToHashSet();
        return new Access(user.ToActor(), IsOwner: false, permissions, isClosed ? [] : user.AllLocations ? null : user.LocationIds,
            role.MaxDiscountPercent, role.MaxRefund, found.HasPasskey, confirmation, user.SessionVersion,
            SessionId: open.Id, MissesSecondStep: missesSecondStep);
    }
}
