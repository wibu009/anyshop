using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Inventory.Domain.Counts;
using AnyShop.Modules.Inventory.Domain.Stock;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Inventory.Infrastructure.Counts;

internal sealed class CountRepository(AnyShopDbContext db) : ICountRepository
{
    public Task<bool> ExistsAsync(Guid id, CancellationToken ct) => db.Set<StockCount>().AnyAsync(c => c.Id == id, ct);

    public async Task<StockCount?> LockAsync(Guid id, CancellationToken ct)
    {
        await db.LockRowsAsync<StockCount>([id], ct);
        return await db.Set<StockCount>().Include(c => c.Lines).SingleOrDefaultAsync(c => c.Id == id, ct);
    }

    public async Task<IReadOnlyList<Guid>> GetStockedVariantIdsAsync(Guid locationId, CancellationToken ct) =>
        await db.Set<StockLevel>().Where(l => l.LocationId == locationId).Select(l => l.VariantId).ToListAsync(ct);

    public async Task<ILookup<Guid, string>> GetSerialsInStockAsync(
        Guid locationId, IReadOnlyCollection<Guid> variantIds, CancellationToken ct) =>
        (await db.Set<StockUnit>()
            .Where(u => u.LocationId == locationId && (u.Status == UnitStatus.InStock || u.Status == UnitStatus.Reserved) && variantIds.Contains(u.VariantId))
            .Select(u => new { u.VariantId, u.Serial }).ToListAsync(ct)).ToLookup(u => u.VariantId, u => u.Serial);

    public void Add(StockCount count) => db.Add(count);
}
