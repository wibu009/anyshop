using AnyShop.Common.Application;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Orders.Domain.Returns;
using AnyShop.Modules.Payments.Contracts;

namespace AnyShop.Modules.Orders.Application.Returns.ReturnGoods;

/// <summary>Takes goods back, returns them to stock and refunds the cash in one transaction.</summary>
internal sealed class ReturnGoodsCommandHandler(
    IReturnRepository returns, IOrderRepository orders, ICatalog catalog, IInventory inventory, IPayments payments,
    IUnitOfWork unitOfWork, ICurrentActor currentActor, TimeProvider clock) : ICommandHandler<ReturnGoodsCommand, SaveOutcome>
{
    public async Task<Result<SaveOutcome>> HandleAsync(ReturnGoodsCommand command, CancellationToken ct)
    {
        var lineIds = command.OrderLineIds!;
        var fingerprint = RequestFingerprint.Of(new { command.OrderId, Lines = lineIds.Order() });
        if (await returns.FindAsync(command.Id, ct) is { } existing)
        {
            return RequestFingerprint.Compare(existing.Fingerprint, fingerprint);
        }

        // Returns of one order take turns here, so the second one sees what the first took back.
        if (await orders.LockAsync(command.OrderId, ct) is not { } order)
        {
            return OrderErrors.NotFound;
        }

        var goodsReturn = order.TakeBack(command.Id, lineIds, await returns.GetReturnedLineIdsAsync(order.Id, ct),
            currentActor.Get(), fingerprint, clock.GetUtcNow());
        if (!goodsReturn.IsSuccess)
        {
            return goodsReturn.Error;
        }

        returns.Add(goodsReturn.Value);
        await unitOfWork.SaveChangesAsync(ct);

        var lines = order.Lines.Where(l => lineIds.Contains(l.Id)).ToList();
        var variants = await catalog.LockVariantsAsync([.. lines.Select(l => l.VariantId)], ct);
        if (!variants.IsSuccess)
        {
            return variants.Error;
        }

        await inventory.TakeBackAsync(goodsReturn.Value.Id, goodsReturn.Value.LocationId,
            [.. lines.Select(l => new StockLine(variants.Value[l.VariantId], l.Quantity, l.UnitCost))], ct);

        var refund = await payments.RefundCashAsync(order.Id, goodsReturn.Value.Id, lines.Sum(l => l.LineTotal), ct);
        if (!refund.IsSuccess)
        {
            return refund.Error;
        }

        order.UpdatePaymentStatus(refund.Value.Paid, refund.Value.Refunded);
        return SaveOutcome.Created;
    }
}
