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

    public async Task<bool> MayTakeTransfersAsync(Guid userId, CancellationToken ct) =>
        await db.Query<User>().Where(u => u.Id == userId)
            .Select(u => new { u.IsOwner, Role = db.Query<Role>().FirstOrDefault(r => r.Id == u.RoleId) }).SingleOrDefaultAsync(ct) is { } person
        && (person.IsOwner || person.Role?.Permissions.Any(p => p is nameof(Permission.TakeTransfers) or nameof(Permission.ConfirmPayments)) == true);

    public async Task<IReadOnlyList<Colleague>> GetCouriersAsync(Guid locationId, CancellationToken ct)
    {
        var people = await db.Query<User>().Where(u => !u.IsDisabled)
            .Select(u => new { User = u, Role = db.Query<Role>().FirstOrDefault(r => r.Id == u.RoleId) }).ToListAsync(ct);
        return
        [
            .. people.Where(p => p.User.IsOwner || (p.Role?.Permissions.Contains(nameof(Permission.Deliver)) == true && p.User.LocationIds?.Contains(locationId) != false))
                .Select(p => new Colleague(p.User.Id, p.User.Name)).OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase),
        ];
    }

    public Task<decimal?> FindMaxDiscountAsync(Guid userId, CancellationToken ct) =>
        db.Query<User>().Where(u => u.Id == userId)
            .Select(u => u.IsOwner ? 100 : db.Query<Role>().Where(r => r.Id == u.RoleId).Select(r => (decimal?)r.MaxDiscountPercent).FirstOrDefault()).SingleOrDefaultAsync(ct);
}
