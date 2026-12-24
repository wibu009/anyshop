using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Storefront.Domain.Designer;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Storefront.Infrastructure.Designer;

internal sealed class DesignerRepository(AnyShopDbContext db) : IDesignerRepository
{
    public async Task<IReadOnlyList<DesignerAccount>> GetAllAsync(CancellationToken ct) => await db.Set<DesignerAccount>().OrderBy(d => d.CreatedAt).ThenBy(d => d.Id).ToListAsync(ct);

    public Task<DesignerAccount?> FindAsync(Guid id, CancellationToken ct) => db.Set<DesignerAccount>().SingleOrDefaultAsync(d => d.Id == id, ct);

    public void Remove(DesignerAccount account) => db.Remove(account);

    public void Add(DesignerAccount account) => db.Add(account);
}
