using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Inventory.Domain.Suppliers;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Inventory.Infrastructure.Suppliers;

internal sealed class SupplierRepository(AnyShopDbContext db) : ISupplierRepository
{
    public Task<Supplier?> FindAsync(Guid id, CancellationToken ct) => db.Set<Supplier>().SingleOrDefaultAsync(s => s.Id == id, ct);

    public void Add(Supplier supplier) => db.Add(supplier);

    public Task<SupplierReturn?> FindReturnAsync(Guid id, CancellationToken ct) => db.Set<SupplierReturn>().SingleOrDefaultAsync(r => r.Id == id, ct);

    public void Add(SupplierReturn goodsReturn) => db.Add(goodsReturn);
}
