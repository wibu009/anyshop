using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Catalog.Domain.ProductTypes;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Catalog.Infrastructure.ProductTypes;

internal sealed class ProductTypeRepository(AnyShopDbContext db) : IProductTypeRepository
{
    public Task<ProductType?> FindAsync(Guid id, CancellationToken ct) =>
        db.Set<ProductType>().SingleOrDefaultAsync(t => t.Id == id, ct);

    public void Add(ProductType type) => db.Add(type);
}
