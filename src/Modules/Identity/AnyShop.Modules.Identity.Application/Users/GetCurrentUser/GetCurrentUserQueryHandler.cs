using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Domain.Authenticators;
using AnyShop.Modules.Identity.Domain.Roles;
using AnyShop.Modules.Identity.Domain.Security;
using AnyShop.Modules.Identity.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Identity.Application.Users.GetCurrentUser;

internal sealed class GetCurrentUserQueryHandler(IReadDb db, ICurrentAccess currentAccess) : IQueryHandler<GetCurrentUserQuery, UserResponse>
{
    public async Task<Result<UserResponse>> HandleAsync(GetCurrentUserQuery query, CancellationToken ct)
    {
        var access = currentAccess.Get();
        var user = await db.Query<User>().SingleAsync(u => u.Id == access.Actor.Id, ct);
        var role = await db.Query<Role>().Where(r => r.Id == user.RoleId).Select(r => r.Name).SingleOrDefaultAsync(ct);
        var app = await db.Query<Authenticator>().SingleOrDefaultAsync(a => a.UserId == user.Id, ct);
        return new UserResponse(user.Id, user.Email, user.Name, user.Type.ToString(), user.IsOwner, role,
            [.. access.Permissions.Select(p => p.ToString())], access.LocationIds, access.HasPasskey, user.MustChangePassword,
            app is null ? null : new AuthenticatorResponse(app.AddedAt, app.RecoveryCodeHashes.Count), access.MissesSecondStep,
            await db.Query<ShopSecurity>().Select(s => s.StoppedAt).SingleOrDefaultAsync(ct));
    }
}
