using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Application;
using AnyShop.Common.Domain.Results;
using AnyShop.Common.Domain;
using AnyShop.Modules.Accounting.Contracts;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Inventory.Application.Stock;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Inventory.Domain.GoodsReceipts;
using AnyShop.Modules.Inventory.Domain.Stock;
using AnyShop.Modules.Inventory.Domain.Suppliers;

namespace AnyShop.Modules.Inventory.Application.GoodsReceipts.ReceiveGoods;

internal sealed class ReceiveGoodsCommandHandler(GoodsReceiver receiver) : ICommandHandler<ReceiveGoodsCommand, SaveOutcome>
{
    public Task<Result<SaveOutcome>> HandleAsync(ReceiveGoodsCommand command, CancellationToken ct) => receiver.ReceiveAsync(command, ct);
}

/// <summary>Puts goods into stock at their cost. Call it inside of a transaction.</summary>
internal sealed class GoodsReceiver(
    IGoodsReceiptRepository receipts, ISupplierRepository suppliers, IStockRepository stock, Reservations reservations, StockKeeper keeper, IInventory inventory,
    ICatalog catalog, Batches batches, ISupplierPayments payments, Currency currency, ICurrentAccess access, ICurrentActor currentActor, TimeProvider clock)
{
    public async Task<Result<SaveOutcome>> ReceiveAsync(ReceiveGoodsCommand command, CancellationToken ct)
    {
        var lines = command.Lines!;
        var fingerprint = RequestFingerprint.Of(new
        {
            command.LocationId, Lines = lines.OrderBy(l => l.VariantId), command.SupplierId, command.SupplierReference, PaidFrom = command.PaidFrom?.ToString(), command.CashShiftId,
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

        var supplier = command.SupplierId is { } supplierId ? await suppliers.FindAsync(supplierId, ct) : null;
        if (command.SupplierId is not null && supplier is not { IsArchived: false })
        {
            return SupplierErrors.NotChosen;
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
            lines.Select(l => GoodsReceiptLine.Create(l.VariantId, l.Serials?.Count ?? l.Quantity!.Value, l.CostOfOne)),
            currentActor.Get(), fingerprint, clock.GetUtcNow(), command.PaidFrom));
        await keeper.BringInAsync(MovementReason.Receipt, command.Id, command.LocationId, stockLines, ct);

        // The same way of rounding as the book of purchases.
        var total = lines.Sum(l => currency.Round((l.Serials?.Count ?? l.Quantity!.Value) * l.CostOfOne));
        if (command.PaidFrom is { } way and not ReceiptPayment.Later && total > 0)
        {
            var paid = await payments.PayAsync(command.Id, command.SupplierId, supplier?.Name, total, Enum.Parse<PaymentSource>(way.ToString()), command.CashShiftId, command.SupplierReference?.Trim(), ct);
            if (!paid.IsSuccess)
            {
                return paid.Error;
            }
        }

        return SaveOutcome.Created;
    }

    private async Task<Result> AddAsync(
        ReceiveGoodsCommand command, ReceiptLine line, VariantInfo variant, List<StockLine> stockLines, CancellationToken ct)
    {
        if (!variant.HasStock)
        {
            return StockErrors.HasNone(variant.Label);
        }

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

            if (!variant.HasBatches && (line.ExpiresOn is not null || !string.IsNullOrWhiteSpace(line.Batch)))
            {
                return StockErrors.BatchesNotUsed(variant.Label);
            }

            if (variant.HasBatches && line.ExpiresOn is null)
            {
                return Error.InvalidField($"lines.{command.Lines!.IndexOf(line)}.expiresOn", $"\"{variant.Label}\" needs the last day on which it may be sold.");
            }

            if (line.ExpiresOn < await batches.GetTodayAsync(ct))
            {
                return Error.InvalidField($"lines.{command.Lines!.IndexOf(line)}.expiresOn", "These goods have expired already. Send them back.");
            }

            stockLines.Add(new StockLine(variant, line.Quantity!.Value, line.CostOfOne) { Lot = line.ExpiresOn is { } day ? new Lot(line.Batch?.Trim() ?? "", day) : null });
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
                unit = StockUnit.Receive(variant.Id, serial, command.LocationId, line.CostOfOne, line.Price, command.Id);
                stock.Add(unit);
            }
            else if (!unit.TryReceiveAgain(command.LocationId, line.CostOfOne, line.Price, command.Id))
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
