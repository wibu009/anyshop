using AnyShop.Common.Application;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Inventory.Domain.Locations;
using AnyShop.Modules.Inventory.Domain.Stock;
using AnyShop.Modules.Inventory.Domain.Transfers;

namespace AnyShop.Modules.Inventory.Application.Transfers.SendGoods;

internal sealed class SendGoodsCommandHandler(
    ITransferRepository transfers, ILocationRepository locations, StockKeeper keeper, IInventory inventory, ICatalog catalog, ICurrentActor currentActor,
    TimeProvider clock) : ICommandHandler<SendGoodsCommand, SaveOutcome>
{
    public async Task<Result<SaveOutcome>> HandleAsync(SendGoodsCommand command, CancellationToken ct)
    {
        var lines = command.Lines!.ConvertAll(l => l with { Serial = l.Serial is null ? null : SerialNumber.Clean(l.Serial) });
        var fingerprint = RequestFingerprint.Of(new
        {
            command.FromId, command.ToId, command.Note, Lines = lines.OrderBy(l => l.VariantId).ThenBy(l => l.Serial, StringComparer.Ordinal),
        });
        if (await transfers.FindAsync(command.Id, ct) is { } existing)
        {
            return RequestFingerprint.Compare(existing.Fingerprint, fingerprint);
        }

        if (command.FromId == command.ToId)
        {
            return TransferErrors.SamePlace;
        }

        // In a fixed order, so two transfers in opposite directions never wait for each other.
        foreach (var id in new[] { command.FromId, command.ToId }.Order())
        {
            // Whoever sends the goods does not have to work where they go.
            var checkedPlace = id == command.FromId ? await inventory.CheckLocationAsync(id, ct)
                : await locations.FindAsync(id, ct) is not { } to ? LocationErrors.NotChosen
                : to.ClosedAt is not null ? LocationErrors.Closed
                : Result.Success;
            if (!checkedPlace.IsSuccess)
            {
                return checkedPlace.Error;
            }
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

        if (lines.FirstOrDefault(l => variants.Value[l.VariantId].HasSerials != l.Serial is not null) is { } wrong)
        {
            var variant = variants.Value[wrong.VariantId];
            return variant.HasSerials ? StockErrors.SerialsRequired(variant.Label) : StockErrors.SerialsNotUsed(variant.Label);
        }

        var units = await inventory.FindUnitsAsync(
            command.FromId, [.. lines.Where(l => l.Serial is not null).Select(l => new SerialNumber(l.VariantId, l.Serial!))], ct);
        if (!units.IsSuccess)
        {
            return units.Error;
        }

        var stockLines = lines.ConvertAll(l =>
        {
            var variant = variants.Value[l.VariantId];
            return l.Serial is not null && units.Value[new SerialNumber(l.VariantId, l.Serial)] is var unit
                ? new StockLine(variant, 1, unit.UnitCost, unit.Id)
                : new StockLine(variant, l.Quantity!.Value, variant.AverageCost);
        });
        transfers.Add(StockTransfer.Send(command.Id, command.FromId, command.ToId, string.IsNullOrWhiteSpace(command.Note) ? null : command.Note.Trim(),
            stockLines.Select(l => StockTransferLine.Create(l.Variant.Id, l.UnitId, l.Quantity)), currentActor.Get(), fingerprint, clock.GetUtcNow()));
        var moved = await keeper.MoveAsync(command.Id, command.FromId, Location.InTransitId, stockLines, ct);
        return moved.IsSuccess ? SaveOutcome.Created : moved.Error;
    }
}
