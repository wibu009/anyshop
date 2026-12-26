using Microsoft.EntityFrameworkCore;
using AnyShop.Modules.Inventory.Domain.Stock;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Inventory.Application.WriteOffs.WriteOffStock;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Inventory.Domain.WriteOffs;

namespace AnyShop.Modules.Inventory.Application.WriteOffs;

internal sealed class RepairStock(WriteOffDesk desk, IWriteOffRepository writeOffs, IReadDb db, IInventory inventory, IUnitOfWork unitOfWork) : IRepairStock
{
    public async Task<Result<IReadOnlyList<StockLine>?>> UseAsync(Guid id, Guid locationId, IReadOnlyCollection<UsedGoods> goods, string note, CancellationToken ct)
    {
        List<WriteOffLine> lines = [.. goods.Select(g => new WriteOffLine(g.VariantId, g.Quantity, g.Serial is null ? null : SerialNumber.Clean(g.Serial))).OrderBy(l => l.VariantId).ThenBy(l => l.Serial, StringComparer.Ordinal).ThenBy(l => l.Quantity)];
        var fingerprint = RequestFingerprint.Of(new { locationId, note, lines });
        if (await writeOffs.FindAsync(id, ct) is { } existing)
        {
            return existing.Fingerprint == fingerprint ? Result.From<IReadOnlyList<StockLine>?>(null) : RequestFingerprint.Reused;
        }

        var location = await inventory.CheckLocationAsync(locationId, ct);
        if (!location.IsSuccess)
        {
            return location.Error;
        }

        var taken = await desk.WriteOffAsync(id, locationId, WriteOffReason.Repair, note, lines, fingerprint, ct, alsoReserved: false);
        if (!taken.IsSuccess)
        {
            return taken.Error;
        }

        await unitOfWork.SaveChangesAsync(ct);
        return Result.From<IReadOnlyList<StockLine>?>(taken.Value);
    }

    public async Task<IReadOnlyCollection<(Guid UnitId, Guid OrderId)>> GetStillSoldAsync(IReadOnlyCollection<(Guid UnitId, Guid OrderId)> pieces, CancellationToken ct)
    {
        var ids = pieces.Select(p => p.UnitId).ToList();
        var sold = await db.Query<StockUnit>().Where(u => ids.Contains(u.Id) && u.Status == UnitStatus.Sold).Select(u => new { u.Id, u.OrderId }).ToListAsync(ct);
        return [.. sold.Select(u => (u.Id, u.OrderId ?? Guid.Empty)).Where(pieces.Contains)];
    }
}
