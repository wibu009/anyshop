using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Identity.Domain.Roles;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Identity.Infrastructure.Roles;

internal sealed class RoleRepository(AnyShopDbContext db) : IRoleRepository
{
    public Task<Role?> FindAsync(Guid id, CancellationToken ct) => db.Set<Role>().SingleOrDefaultAsync(r => r.Id == id, ct);

    public Task<bool> AnyAsync(CancellationToken ct) => db.Set<Role>().AnyAsync(ct);

    public void Add(Role role) => db.Add(role);
}
