using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Inventory.Domain.Stock;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Inventory.Infrastructure.Stock;

internal sealed class StockRepository(AnyShopDbContext db) : IStockRepository
{
    public async Task<IReadOnlyList<StockLevel>> GetLevelsAsync(IReadOnlyCollection<Guid> variantIds, CancellationToken ct) =>
        await db.Set<StockLevel>().Where(l => variantIds.Contains(l.VariantId)).ToListAsync(ct);

    public async Task<IReadOnlyList<StockUnit>> GetUnitsAsync(IReadOnlyCollection<Guid> unitIds, CancellationToken ct) =>
        await db.Set<StockUnit>().Where(u => unitIds.Contains(u.Id)).ToListAsync(ct);

    public async Task<IReadOnlyList<StockUnit>> GetUnitsBySerialAsync(
        IReadOnlyCollection<Guid> variantIds, IReadOnlyCollection<string> serials, CancellationToken ct) =>
        await db.Set<StockUnit>().Where(u => variantIds.Contains(u.VariantId) && serials.Contains(u.Serial)).ToListAsync(ct);

    public void Add(StockLevel level) => db.Add(level);

    public void Add(StockUnit unit) => db.Add(unit);

    public void Add(StockMovement movement) => db.Add(movement);
}
