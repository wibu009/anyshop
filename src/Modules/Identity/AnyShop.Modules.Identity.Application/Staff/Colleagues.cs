using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Identity.Domain.Roles;
using AnyShop.Modules.Identity.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Identity.Application.Staff;

internal sealed class Colleagues(IReadDb db) : IColleagues
{
    public async Task<bool> CanApproveRefundsAsync(Guid exceptUserId, CancellationToken ct)
    {
        var others = await db.Query<User>()
            .Where(u => u.Id != exceptUserId && u.Type == ActorType.Human && !u.IsDisabled)
            .Select(u => new { u.IsOwner, Role = db.Query<Role>().FirstOrDefault(r => r.Id == u.RoleId) }).ToListAsync(ct);
        return others.Any(o => o.IsOwner || o.Role?.Permissions.Contains(nameof(Permission.ApproveRefunds)) == true);
    }
}
