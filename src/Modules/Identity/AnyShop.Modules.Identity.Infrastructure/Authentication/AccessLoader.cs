using System.Security.Claims;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Modules.Identity.Application.Accounts;
using AnyShop.Modules.Identity.Domain.Passkeys;
using AnyShop.Modules.Identity.Domain.Roles;
using AnyShop.Modules.Identity.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Identity.Infrastructure.Authentication;

/// <summary>
/// Looks up what an account may do. It runs on every request, so closing an account, changing a role or ending the
/// sessions works at once.
/// </summary>
internal sealed class AccessLoader(IReadDb db, IdentitySettings settings)
{
    /// <returns>Null if the session is no longer valid.</returns>
    public async Task<Access?> LoadAsync(ClaimsPrincipal? session, CancellationToken ct)
    {
        var id = session.GetUserId();
        var found = await db.Query<User>().Where(u => u.Id == id)
            .Select(u => new
            {
                User = u, Role = db.Query<Role>().FirstOrDefault(r => r.Id == u.RoleId), HasPasskey = db.Query<Passkey>().Any(p => p.UserId == u.Id),
            })
            .SingleOrDefaultAsync(ct);
        if (found is null || found.User.IsDisabled || !settings.Allows(found.User.IsSample) || session.GetSessionVersion() != found.User.SessionVersion)
        {
            return null;
        }

        var (user, role, confirmation) = (found.User, found.Role, session.GetConfirmation());
        if (user.IsOwner)
        {
            return Access.ForOwner(user.ToActor(), found.HasPasskey, confirmation, user.SessionVersion);
        }

        if (role is null)
        {
            return null;
        }

        // Until the password from the owner is replaced, the account can do nothing else.
        var permissions = user.MustChangePassword
            ? []
            : role.Permissions.Where(name => Enum.IsDefined(typeof(Permission), name)).Select(Enum.Parse<Permission>).ToHashSet();
        return new Access(user.ToActor(), IsOwner: false, permissions, user.MustChangePassword ? [] : user.AllLocations ? null : user.LocationIds,
            role.MaxDiscountPercent, role.MaxRefund, found.HasPasskey, confirmation, user.SessionVersion);
    }
}
