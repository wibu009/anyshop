using AnyShop.Common.Application;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Inventory.Application.Stock;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Inventory.Domain.Locations;
using AnyShop.Modules.Inventory.Domain.Stock;
using AnyShop.Modules.Inventory.Domain.Transfers;
using AnyShop.Modules.Inventory.Domain.WriteOffs;

namespace AnyShop.Modules.Inventory.Application.Transfers.ReceiveTransfer;

internal sealed class ReceiveTransferCommandHandler(
    ITransferRepository transfers, IWriteOffRepository writeOffs, StockKeeper keeper, Batches batches, Reservations reservations, IInventory inventory, ICatalog catalog, ICurrentActor currentActor, ICurrentAccess access, IAuditLog audit,
    TimeProvider clock) : ICommandHandler<ReceiveTransferCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(ReceiveTransferCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        var inputs = checks.Items(command.Arrived ?? [], "arrived");
        checks.That(inputs.DistinctBy(l => l.LineId).Count() == inputs.Count && inputs.All(l => l.Quantity is >= 0 && Quantity.IsFine(l.Quantity.Value)), "arrived",
            "Enter how much of each product arrived, with at most three decimals.");
        if (checks.Error is { } error)
        {
            return error;
        }

        if (await transfers.FindAsync(command.Id, ct) is not { } transfer)
        {
            return TransferErrors.NotFound;
        }

        var arrived = inputs.ToDictionary(l => l.LineId, l => l.Quantity!.Value);
        if (arrived.Any(a => transfer.Lines.SingleOrDefault(l => l.Id == a.Key) is not { } line || a.Value > line.Quantity))
        {
            return TransferErrors.WrongQuantity;
        }

        var placeId = command.CameBack ? transfer.FromId : transfer.ToId;
        var place = await inventory.CheckLocationAsync(placeId, ct);
        if (!place.IsSuccess)
        {
            return place.Error == LocationErrors.NotYours ? TransferErrors.NotFound : place.Error;
        }

        if (transfer.ClosedAt is not null)
        {
            // The answer to the first click got lost.
            return transfer.CameBack == command.CameBack && transfer.Lines.All(l => l.Arrived == arrived.GetValueOrDefault(l.Id, l.Quantity)) ? transfer.Id : TransferErrors.Received;
        }

        var variants = await catalog.LockVariantsAsync([.. transfer.Lines.Select(l => l.VariantId).Distinct()], ct);
        if (!variants.IsSuccess)
        {
            return variants.Error;
        }

        if (transfer.Lines.Where(l => arrived.ContainsKey(l.Id)).Select(l => variants.Value[l.VariantId].CheckQuantity(arrived[l.Id])).FirstOrDefault(p => p is not null) is { } divided)
        {
            return divided;
        }

        var units = await keeper.GetUnitsAsync(transfer.Lines.Select(l => new StockLine(variants.Value[l.VariantId], l.Quantity, 0, l.UnitId)), ct);
        transfer.Receive(arrived, command.CameBack, currentActor.Get(), clock.GetUtcNow());
        // What arrives is what this transfer sent, and not what another one has on the road.
        var sent = await batches.FindSentAsync(transfer.Id, [], transfer.Lines.Select(l => new StockLine(variants.Value[l.VariantId], l.Quantity, 0)), Location.InTransitId, ct);
        var moved = await keeper.MoveAsync(transfer.Id, Location.InTransitId, placeId, Lines(l => l.Arrived!.Value), ct);
        if (!moved.IsSuccess)
        {
            return moved.Error;
        }

        // An online order may have waited for this piece since it was sold without a connection.
        foreach (var line in transfer.Lines.Where(l => l.UnitId is not null && l.Arrived > 0))
        {
            await reservations.HoldAgainAsync(units[line.UnitId!.Value], ct);
        }

        var missing = Lines(l => l.Quantity - l.Arrived!.Value);
        if (missing.Count > 0)
        {
            // Somebody at the other location sees what is missing. Without them, it is an ordinary write-off.
            if (command.CameBack && !access.Get().Has(Permission.AdjustStock))
            {
                return TransferErrors.LossNeedsPermission;
            }

            audit.Record(new AuditEvent("transfer.lost", "Transfer", transfer.Id.ToString(),
                $"Goods got lost between two locations: {string.Join(", ", missing.Select(l => $"{DecimalText.Format(l.Quantity)} × {l.Variant.Label}"))}"));
            var lossId = Guid.CreateVersion7();
            writeOffs.Add(StockWriteOff.Create(lossId, Location.InTransitId, WriteOffReason.Lost, "It did not arrive at the other location",
                missing.Select(l => StockWriteOffLine.Create(l.Variant.Id, l.UnitId, l.Quantity, l.UnitCost)), currentActor.Get(), transfer.Fingerprint, clock.GetUtcNow()));
            var lost = await keeper.TakeOutAsync(MovementReason.WriteOff, lossId, Location.InTransitId, missing, UnitStatus.Lost, leaveReserved: false, ct);
            if (!lost.IsSuccess)
            {
                return lost.Error;
            }
        }

        return transfer.Id;

        List<StockLine> Lines(Func<StockTransferLine, decimal> quantity) =>
        [
            .. transfer.Lines.Where(l => quantity(l) > 0).Select(l => new StockLine(variants.Value[l.VariantId], quantity(l),
                l.UnitId is { } unitId ? units[unitId].UnitCost : variants.Value[l.VariantId].AverageCost, l.UnitId)).SelectMany(sent.Split),
        ];
    }
}
