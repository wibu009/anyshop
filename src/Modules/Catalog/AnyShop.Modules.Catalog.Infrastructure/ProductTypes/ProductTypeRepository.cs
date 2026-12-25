using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Catalog.Domain.ProductTypes;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Catalog.Infrastructure.ProductTypes;

internal sealed class ProductTypeRepository(AnyShopDbContext db) : IProductTypeRepository
{
    public async Task<IReadOnlyList<ProductType>> GetAllAsync(CancellationToken ct) => await db.Set<ProductType>().ToListAsync(ct);

    public async Task<ProductType?> LockAsync(Guid id, CancellationToken ct)
    {
        await db.LockRowsAsync<ProductType>([id], ct);
        return await db.Set<ProductType>().SingleOrDefaultAsync(t => t.Id == id, ct);
    }

    public async Task LockAsync(IReadOnlyCollection<string> keys, CancellationToken ct)
    {
        var ids = await db.Set<ProductType>().Where(t => keys.Contains(t.Key)).Select(t => t.Id).ToListAsync(ct);
        await db.LockRowsAsync<ProductType>(ids, ct);
    }

    public async Task LockAllAsync(CancellationToken ct) => await db.LockRowsAsync<ProductType>(await db.Set<ProductType>().Select(t => t.Id).ToListAsync(ct), ct);

    public void Add(ProductType type) => db.Add(type);
}
