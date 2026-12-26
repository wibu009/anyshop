using AnyShop.Modules.Orders.Application.Online;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Orders.Domain.Returns;
using AnyShop.Modules.Payments.Contracts;

namespace AnyShop.Modules.Orders.Application.Returns.ReturnGoods;

/// <summary>Takes goods back, returns them to stock and refunds the cash in one transaction.</summary>
internal sealed class ReturnGoodsCommandHandler(IReturnRepository returns, IOrderRepository orders, ReturnDesk desk, ICurrentAccess access, IPayments payments, OrderDebt debt)
    : ICommandHandler<ReturnGoodsCommand, SaveOutcome>
{
    public async Task<Result<SaveOutcome>> HandleAsync(ReturnGoodsCommand command, CancellationToken ct)
    {
        var items = ReturnLineInput.ToItems(command.Lines!);
        var fingerprint = RequestFingerprint.Of(new { command.OrderId, Lines = items, command.CashShiftId, RefundLater = command.RefundLater ? true : (bool?)null, command.LocationId, command.ExpectedRefund });
        if (await returns.FindAsync(command.Id, ct) is { } existing)
        {
            return RequestFingerprint.Compare(existing.Fingerprint, fingerprint);
        }

        // Returns of one order take turns here, so the second one sees what the first took back.
        if (await orders.LockAsync(command.OrderId, ct) is not { } order || !access.Get().CanUse(order.LocationId))
        {
            return OrderErrors.NotFound;
        }

        var taken = await desk.TakeBackAsync(order, command.Id, items, command.AllowLate, fingerprint, [], ct, command.LocationId);
        if (!taken.IsSuccess)
        {
            return taken.Error;
        }

        var amount = await desk.GetRefundAsync(order, taken.Value, ct);
        if (command.ExpectedRefund is { } expected && expected != amount)
        {
            return OrderErrors.RefundChanged(amount, expected, order.Currency);
        }

        // The customer bought it at a marketplace and gets the money back there, and it takes that off from its payouts (rule 5.27).
        if (order.IsOfMarketplace && await payments.RefundByCollectorAsync(order.Id, taken.Value.Id, amount, ct))
        {
            await debt.UpdateAsync(order, ct);
            return SaveOutcome.Created;
        }

        if (command.RefundLater)
        {
            // What a gift card paid goes back to it at once. Only the rest waits for another way (rule 6.6).
            var back = await payments.RefundAsync(new ReturnRefund(order.Id, taken.Value.Id, taken.Value.LocationId, null, amount, OnlyGiftCards: true), ct);
            if (!back.IsSuccess)
            {
                return back.Error;
            }

            await debt.UpdateAsync(order, ct);
            return SaveOutcome.Created;
        }

        var refund = await payments.RefundAsync(
            new ReturnRefund(order.Id, taken.Value.Id, taken.Value.LocationId, command.CashShiftId, amount), ct);
        if (!refund.IsSuccess)
        {
            return refund.Error;
        }

        await debt.UpdateAsync(order, ct);
        return SaveOutcome.Created;
    }
}
