using AnyShop.Common.Application;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Inventory.Domain.Stock;
using AnyShop.Modules.Inventory.Domain.WriteOffs;

namespace AnyShop.Modules.Inventory.Application.WriteOffs.WriteOffStock;

internal sealed class WriteOffStockCommandHandler(
    IWriteOffRepository writeOffs, StockKeeper keeper, IInventory inventory, ICatalog catalog, ICurrentActor currentActor,
    TimeProvider clock) : ICommandHandler<WriteOffStockCommand, SaveOutcome>
{
    public async Task<Result<SaveOutcome>> HandleAsync(WriteOffStockCommand command, CancellationToken ct)
    {
        var lines = command.Lines!.ConvertAll(l => l with { Serial = l.Serial is null ? null : SerialNumber.Clean(l.Serial) });
        var fingerprint = RequestFingerprint.Of(new
        {
            command.LocationId, Reason = command.Reason.ToString(), command.Note,
            Lines = lines.OrderBy(l => l.VariantId).ThenBy(l => l.Serial, StringComparer.Ordinal).ThenBy(l => l.BatchId),
        });
        if (await writeOffs.FindAsync(command.Id, ct) is { } existing)
        {
            return RequestFingerprint.Compare(existing.Fingerprint, fingerprint);
        }

        var location = await inventory.CheckLocationAsync(command.LocationId, ct);
        if (!location.IsSuccess)
        {
            return location.Error;
        }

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
            command.LocationId, [.. lines.Where(l => l.Serial is not null).Select(l => new SerialNumber(l.VariantId, l.Serial!))], ct,
            // A piece that an order holds can break as well (rule 5.11).
            alsoReserved: true);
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
        writeOffs.Add(StockWriteOff.Create(command.Id, command.LocationId, command.Reason!.Value, command.Note?.Trim(),
            stockLines.Select(l => StockWriteOffLine.Create(l.Variant.Id, l.UnitId, l.Quantity, l.UnitCost)), currentActor.Get(), fingerprint,
            clock.GetUtcNow()));
        var taken = await keeper.TakeOutAsync(MovementReason.WriteOff, command.Id, command.LocationId, stockLines,
            command.Reason == WriteOffReason.Damaged ? UnitStatus.Damaged : UnitStatus.Lost, leaveReserved: false, ct);
        return taken.IsSuccess ? SaveOutcome.Created : taken.Error;
    }
}
