using AnyShop.Common.Application;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Inventory.Domain.GoodsReceipts;

namespace AnyShop.Modules.Inventory.Application.GoodsReceipts.ReceiveGoods;

internal sealed class ReceiveGoodsCommandHandler(
    IGoodsReceiptRepository receipts, InventoryService inventory, ICatalog catalog,
    ICurrentActor currentActor, TimeProvider clock) : ICommandHandler<ReceiveGoodsCommand, SaveOutcome>
{
    public async Task<Result<SaveOutcome>> HandleAsync(ReceiveGoodsCommand command, CancellationToken ct)
    {
        var lines = command.Lines!;
        var fingerprint = RequestFingerprint.Of(new { command.LocationId, Lines = lines.OrderBy(l => l.VariantId) });
        if (await receipts.FindAsync(command.Id, ct) is { } existing)
        {
            return RequestFingerprint.Compare(existing.Fingerprint, fingerprint);
        }

        var location = await inventory.CheckLocationAsync(command.LocationId, ct);
        if (!location.IsSuccess)
        {
            return location.Error;
        }

        var variants = await catalog.LockVariantsAsync([.. lines.Select(l => l.VariantId)], ct);
        if (!variants.IsSuccess)
        {
            return variants.Error;
        }

        var receipt = GoodsReceipt.Create(command.Id, command.LocationId,
            lines.Select(l => GoodsReceiptLine.Create(l.VariantId, l.Quantity!.Value, l.UnitCost!.Value)),
            currentActor.Get(), fingerprint, clock.GetUtcNow());
        receipts.Add(receipt);
        await inventory.ReceiveAsync(receipt.Id, receipt.LocationId,
            [.. receipt.Lines.Select(l => new StockLine(variants.Value[l.VariantId], l.Quantity, l.UnitCost))], ct);
        return SaveOutcome.Created;
    }
}
