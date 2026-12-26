using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Inventory.Application.WriteOffs.WriteOffStock;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Inventory.Domain.WriteOffs;

namespace AnyShop.Modules.Inventory.Application.WriteOffs;

internal sealed class RepairStock(WriteOffDesk desk, IInventory inventory, IUnitOfWork unitOfWork) : IRepairStock
{
    public async Task<Result<IReadOnlyList<StockLine>>> UseAsync(Guid id, Guid locationId, IReadOnlyCollection<UsedGoods> goods, string note, CancellationToken ct)
    {
        var location = await inventory.CheckLocationAsync(locationId, ct);
        if (!location.IsSuccess)
        {
            return location.Error;
        }

        List<WriteOffLine> lines = [.. goods.Select(g => new WriteOffLine(g.VariantId, g.Quantity, g.Serial is null ? null : SerialNumber.Clean(g.Serial)))];
        var taken = await desk.WriteOffAsync(id, locationId, WriteOffReason.Repair, note, lines, RequestFingerprint.Of(new { locationId, note, lines }), ct, alsoReserved: false);
        if (taken.IsSuccess)
        {
            await unitOfWork.SaveChangesAsync(ct);
        }

        return taken;
    }
}
