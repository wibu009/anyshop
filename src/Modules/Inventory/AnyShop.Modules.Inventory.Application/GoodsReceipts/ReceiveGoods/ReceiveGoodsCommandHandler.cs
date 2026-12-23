using AnyShop.Modules.Inventory.Application.Stock;
using AnyShop.Common.Application;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Inventory.Domain.GoodsReceipts;
using AnyShop.Modules.Inventory.Domain.Stock;
using AnyShop.Modules.Inventory.Domain.Suppliers;

namespace AnyShop.Modules.Inventory.Application.GoodsReceipts.ReceiveGoods;

internal sealed class ReceiveGoodsCommandHandler(
    IGoodsReceiptRepository receipts, ISupplierRepository suppliers, IStockRepository stock, Reservations reservations, StockKeeper keeper, IInventory inventory,
    ICatalog catalog, ICurrentAccess access, ICurrentActor currentActor, TimeProvider clock) : ICommandHandler<ReceiveGoodsCommand, SaveOutcome>
{
    public async Task<Result<SaveOutcome>> HandleAsync(ReceiveGoodsCommand command, CancellationToken ct)
    {
        var lines = command.Lines!;
        var fingerprint = RequestFingerprint.Of(new
        {
            command.LocationId, Lines = lines.OrderBy(l => l.VariantId), command.SupplierId, command.SupplierReference,
        });
        if (await receipts.FindAsync(command.Id, ct) is { } existing)
        {
            return RequestFingerprint.Compare(existing.Fingerprint, fingerprint);
        }

        var location = await inventory.CheckLocationAsync(command.LocationId, ct);
        if (!location.IsSuccess)
        {
            return location.Error;
        }

        if (lines.Any(l => l.Price is not null) && !access.Get().Has(Permission.ManageProducts))
        {
            return StockErrors.PriceNotAllowed;
        }

        if (command.SupplierId is { } supplierId && await suppliers.FindAsync(supplierId, ct) is not { IsArchived: false })
        {
            return SupplierErrors.NotChosen;
        }

        var variants = await catalog.LockVariantsAsync([.. lines.Select(l => l.VariantId).Distinct()], ct);
        if (!variants.IsSuccess)
        {
            return variants.Error;
        }

        var stockLines = new List<StockLine>();
        foreach (var line in lines)
        {
            var variant = variants.Value[line.VariantId];
            var added = await AddAsync(command, line, variant, stockLines, ct);
            if (!added.IsSuccess)
            {
                return added.Error;
            }
        }

        receipts.Add(GoodsReceipt.Create(command.Id, command.LocationId, command.SupplierId, command.SupplierReference?.Trim(),
            lines.Select(l => GoodsReceiptLine.Create(l.VariantId, l.Serials?.Count ?? l.Quantity!.Value, l.UnitCost!.Value)),
            currentActor.Get(), fingerprint, clock.GetUtcNow()));
        await keeper.BringInAsync(MovementReason.Receipt, command.Id, command.LocationId, stockLines, ct);
        return SaveOutcome.Created;
    }

    private async Task<Result> AddAsync(
        ReceiveGoodsCommand command, ReceiptLine line, VariantInfo variant, List<StockLine> stockLines, CancellationToken ct)
    {
        if (variant.IsArchived)
        {
            return StockErrors.Archived(variant.Label);
        }

        if (!variant.HasSerials)
        {
            if (line.Serials is not null)
            {
                return StockErrors.SerialsNotUsed(variant.Label);
            }

            stockLines.Add(new StockLine(variant, line.Quantity!.Value, line.UnitCost!.Value));
            return Result.Success;
        }

        if (line.Serials is null)
        {
            return StockErrors.SerialsRequired(variant.Label);
        }

        var serials = line.Serials.Select(SerialNumber.Clean).ToList();
        var known = (await stock.GetUnitsBySerialAsync([variant.Id], serials, ct)).ToDictionary(u => u.Serial);
        foreach (var serial in serials)
        {
            if (!known.TryGetValue(serial, out var unit))
            {
                unit = StockUnit.Receive(variant.Id, serial, command.LocationId, line.UnitCost!.Value, line.Price, command.Id);
                stock.Add(unit);
            }
            else if (!unit.TryReceiveAgain(command.LocationId, line.UnitCost!.Value, line.Price, command.Id))
            {
                return StockErrors.SerialExists(serial);
            }
            else
            {
                await reservations.HoldAgainAsync(unit, ct);
            }

            stockLines.Add(new StockLine(variant, 1, unit.UnitCost, unit.Id));
        }

        return Result.Success;
    }
}
