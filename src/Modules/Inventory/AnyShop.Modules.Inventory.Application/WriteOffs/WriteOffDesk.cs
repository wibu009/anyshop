using System.Collections.ObjectModel;
using AnyShop.Common.Application;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Inventory.Application.WriteOffs.WriteOffStock;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Inventory.Domain.Stock;
using AnyShop.Modules.Inventory.Domain.WriteOffs;

namespace AnyShop.Modules.Inventory.Application.WriteOffs;

/// <summary>Takes goods out of the stock that nobody buys, for whatever reason.</summary>
internal sealed class WriteOffDesk(IWriteOffRepository writeOffs, StockKeeper keeper, IInventory inventory, ICatalog catalog, ICurrentActor currentActor, TimeProvider clock)
{
    /// <param name="alsoReserved">Also what online orders hold and what has expired. Somebody throws it away, and does not use it.</param>
    /// <returns>What left, with its names.</returns>
    public async Task<Result<IReadOnlyList<StockLine>>> WriteOffAsync(
        Guid id, Guid locationId, WriteOffReason reason, string? note, IReadOnlyCollection<WriteOffLine> asked, string fingerprint, CancellationToken ct, bool alsoReserved)
    {
        var lines = asked.ToList();
        var variants = await catalog.LockVariantsAsync([.. lines.Select(l => l.VariantId).Distinct()], ct);
        if (!variants.IsSuccess)
        {
            return variants.Error;
        }

        if (lines.Select(l => variants.Value[l.VariantId].CheckQuantity(l.Quantity)).FirstOrDefault(p => p is not null) is { } divided)
        {
            return divided;
        }

        if (variants.Value.Values.FirstOrDefault(v => !v.HasStock) is { } made)
        {
            return StockErrors.HasNone(made.Label);
        }

        if (lines.FirstOrDefault(l => l.BatchId is not null && !variants.Value[l.VariantId].HasBatches) is { } whole)
        {
            return StockErrors.BatchesNotUsed(variants.Value[whole.VariantId].Label);
        }

        if (lines.FirstOrDefault(l => variants.Value[l.VariantId].HasSerials != l.Serial is not null) is { } wrong)
        {
            var variant = variants.Value[wrong.VariantId];
            return variant.HasSerials ? StockErrors.SerialsRequired(variant.Label) : StockErrors.SerialsNotUsed(variant.Label);
        }

        var units = await inventory.FindUnitsAsync(
            locationId, [.. lines.Where(l => l.Serial is not null).Select(l => new SerialNumber(l.VariantId, l.Serial!))], ct, alsoReserved);
        if (!units.IsSuccess)
        {
            return units.Error;
        }

        var stockLines = lines.ConvertAll(l =>
        {
            var variant = variants.Value[l.VariantId];
            return l.Serial is not null && units.Value[new SerialNumber(l.VariantId, l.Serial)] is var unit
                ? new StockLine(variant, 1, unit.UnitCost, unit.Id)
                : new StockLine(variant, l.Quantity!.Value, variant.AverageCost) { BatchId = l.BatchId };
        });
        writeOffs.Add(StockWriteOff.Create(id, locationId, reason, note,
            stockLines.Select(l => StockWriteOffLine.Create(l.Variant.Id, l.UnitId, l.Quantity, l.UnitCost)), currentActor.Get(), fingerprint,
            clock.GetUtcNow()));
        var taken = await keeper.TakeOutAsync(MovementReason.WriteOff, id, locationId, stockLines,
            reason == WriteOffReason.Lost ? UnitStatus.Lost : UnitStatus.Damaged, leaveReserved: !alsoReserved, ct, onlyGood: !alsoReserved);
        return taken.IsSuccess ? Result.From<IReadOnlyList<StockLine>>(stockLines) : taken.Error;
    }
}
