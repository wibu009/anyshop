using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Catalog.Domain.Products;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Catalog.Infrastructure.Products;

internal sealed class ProductRepository(AnyShopDbContext db) : IProductRepository
{
    public void Add(Product product) => db.Add(product);

    public async Task<Variant?> FindVariantAsync(Guid variantId, CancellationToken ct) =>
        await db.Set<Variant>().FindAsync([variantId], ct);

    public async Task<IReadOnlyList<Variant>> LockVariantsAsync(IReadOnlyCollection<Guid> variantIds, CancellationToken ct)
    {
        await db.LockRowsAsync<Variant>(variantIds, ct);
        return await db.Set<Variant>().Include(v => v.Product).Where(v => variantIds.Contains(v.Id)).ToListAsync(ct);
    }
}
