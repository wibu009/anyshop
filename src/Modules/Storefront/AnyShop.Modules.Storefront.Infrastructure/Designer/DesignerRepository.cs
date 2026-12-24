using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Storefront.Domain.Designer;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Storefront.Infrastructure.Designer;

internal sealed class DesignerRepository(AnyShopDbContext db) : IDesignerRepository
{
    public Task<DesignerAccount?> FindAsync(CancellationToken ct) => db.Set<DesignerAccount>().OrderByDescending(d => d.ChangedAt).FirstOrDefaultAsync(ct);

    public void Remove(DesignerAccount account) => db.Remove(account);

    public void Add(DesignerAccount account) => db.Add(account);
}
