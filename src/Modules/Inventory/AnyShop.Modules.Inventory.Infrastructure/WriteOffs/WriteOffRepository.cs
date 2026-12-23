using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Inventory.Domain.WriteOffs;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Inventory.Infrastructure.WriteOffs;

internal sealed class WriteOffRepository(AnyShopDbContext db) : IWriteOffRepository
{
    public Task<StockWriteOff?> FindAsync(Guid id, CancellationToken ct) =>
        db.Set<StockWriteOff>().SingleOrDefaultAsync(w => w.Id == id, ct);

    public void Add(StockWriteOff writeOff) => db.Add(writeOff);
}
