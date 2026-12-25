using System.Collections.ObjectModel;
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

    public async Task<IReadOnlyList<StockUnit>> GetUnitsOnHandAsync(Guid variantId, Guid locationId, CancellationToken ct) =>
        await db.Set<StockUnit>().Where(u => u.VariantId == variantId && u.LocationId == locationId
            && (u.Status == UnitStatus.InStock || u.Status == UnitStatus.Reserved))
            .ToListAsync(ct);

    public async Task<IReadOnlyDictionary<Guid, long>> GetLastMovementIdsAsync(IReadOnlyCollection<Guid> variantIds, CancellationToken ct) =>
        await db.Set<StockMovement>().Where(m => variantIds.Contains(m.VariantId)).GroupBy(m => m.VariantId)
            .Select(g => new { g.Key, Last = g.Max(m => m.Id) }).ToDictionaryAsync(g => g.Key, g => g.Last, ct);

    public async Task<IReadOnlyList<StockMovement>> GetMovementsAfterAsync(
        Guid variantId, Guid locationId, long movementId, CancellationToken ct) =>
        await db.Set<StockMovement>().AsNoTracking()
            .Where(m => m.VariantId == variantId && m.LocationId == locationId && m.Id > movementId).ToListAsync(ct);

    public async Task<IReadOnlyList<StockBatch>> GetBatchesAsync(IReadOnlyCollection<Guid> variantIds, CancellationToken ct) =>
        await db.Set<StockBatch>().Where(b => variantIds.Contains(b.VariantId)).ToListAsync(ct);

    public async Task<IReadOnlyList<StockMovement>> GetMovementsOfAsync(IReadOnlyCollection<Guid> sourceIds, IReadOnlyCollection<Guid> variantIds, CancellationToken ct) =>
        await db.Set<StockMovement>().AsNoTracking().Where(m => variantIds.Contains(m.VariantId) && sourceIds.Contains(m.SourceId)).ToListAsync(ct);

    public async Task<IReadOnlyList<StockReservation>> GetActiveReservationsAsync(Guid orderId, CancellationToken ct) =>
        await db.Set<StockReservation>().Where(r => r.OrderId == orderId && r.ClosedAt == null).ToListAsync(ct);

    public Task<StockReservation?> FindActiveReservationAsync(Guid unitId, CancellationToken ct) =>
        db.Set<StockReservation>().SingleOrDefaultAsync(r => r.UnitId == unitId && r.ClosedAt == null, ct);

    public void Add(StockLevel level) => db.Add(level);

    public void Add(StockUnit unit) => db.Add(unit);

    public void Add(StockBatch batch) => db.Add(batch);

    public void Add(StockMovement movement) => db.Add(movement);

    public void Add(StockReservation reservation) => db.Add(reservation);
}
