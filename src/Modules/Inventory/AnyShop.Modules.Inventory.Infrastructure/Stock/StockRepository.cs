using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Inventory.Domain.Stock;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Inventory.Infrastructure.Stock;

internal sealed class StockRepository(AnyShopDbContext db) : IStockRepository
{
    public async Task<IReadOnlyList<StockLevel>> GetLevelsAsync(IReadOnlyCollection<Guid> variantIds, CancellationToken ct) =>
        await db.Set<StockLevel>().Where(l => variantIds.Contains(l.VariantId)).ToListAsync(ct);

    public void Add(StockLevel level) => db.Add(level);

    public void Add(StockMovement movement) => db.Add(movement);
}
