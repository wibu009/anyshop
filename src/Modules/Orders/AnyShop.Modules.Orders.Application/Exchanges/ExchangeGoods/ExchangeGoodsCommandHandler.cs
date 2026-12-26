using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Orders.Application.Customers;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Orders.Application.CounterSales;
using AnyShop.Modules.Orders.Application.Online;
using AnyShop.Modules.Orders.Application.Returns;
using AnyShop.Modules.Orders.Domain.Customers;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Orders.Domain.Returns;
using AnyShop.Modules.Payments.Contracts;

namespace AnyShop.Modules.Orders.Application.Exchanges.ExchangeGoods;

/// <summary>Saves both halves of an exchange together, or nothing at all.</summary>
internal sealed class ExchangeGoodsCommandHandler(
    PointsDesk points, IOrderRepository orders, IReturnRepository returns, ReturnDesk desk, ICurrentAccess access, CounterSeller seller, ICatalog catalog, IPayments payments, CounterPayments counter, OrderDebt debt,
    Currency currency) : ICommandHandler<ExchangeGoodsCommand, SaveOutcome>
{
    public async Task<Result<SaveOutcome>> HandleAsync(ExchangeGoodsCommand command, CancellationToken ct)
    {
        var items = ReturnLineInput.ToItems(command.ReturnedLines!);
        var sale = SaleContent.Create(command.Lines!, command.Discount, command.DiscountReason) with { ConfirmedRules = command.ConfirmedRules };
        var fingerprint = RequestFingerprint.Of(new
        {
            Exchange = command.OrderId, Returned = items, Lines = sale.SortedLines, command.ExpectedDifference, sale.Discount, sale.DiscountReason,
            command.CashShiftId, command.CashReceived, command.Transfer, command.LocationId, command.GiftCards,
        });
        if ((await orders.FindAsync(command.Id, ct))?.Fingerprint is { } existing)
        {
            return RequestFingerprint.Compare(existing, fingerprint);
        }

        if (await returns.FindAsync(command.Id, ct) is { } otherReturn)
        {
            return RequestFingerprint.Compare(otherReturn.Fingerprint, fingerprint);
        }

        if (await orders.LockAsync(command.OrderId, ct) is not { } oldOrder || !access.Get().CanUse(oldOrder.LocationId))
        {
            return OrderErrors.NotFound;
        }

        if (oldOrder.Due > 0)
        {
            return CustomerErrors.PayFirst;
        }

        // The same person pays the same prices (rule 2.18).
        sale = sale with { CustomerId = oldOrder.CustomerId, Exchanged = oldOrder };
        var taken = await desk.TakeBackAsync(oldOrder, command.Id, items, command.AllowLate, fingerprint, sale.VariantIds, ct, command.LocationId);
        if (!taken.IsSuccess)
        {
            return taken.Error;
        }

        // They are locked already. This reads the average cost again, because the returned goods may have changed it.
        var variants = await catalog.LockVariantsAsync(sale.VariantIds, ct);
        if (!variants.IsSuccess)
        {
            return variants.Error;
        }

        var ordered = await seller.TakeOrderAsync(command.Id, taken.Value.LocationId, sale, variants.Value, taken.Value.Id, fingerprint, ct);
        if (!ordered.IsSuccess)
        {
            return ordered.Error;
        }

        var (newOrder, returned) = (ordered.Value, taken.Value.Amount);
        if (newOrder.Total - returned != command.ExpectedDifference)
        {
            return OrderErrors.TotalChanged(newOrder.Total - returned, command.ExpectedDifference!.Value, currency.Code);
        }

        if (oldOrder.CustomerId is { } customerId)
        {
            newOrder.SellTo(customerId, paidLater: 0);
        }

        var handedOver = await seller.HandOverAsync(newOrder, variants.Value, ct);
        return handedOver.IsSuccess ? await SettleAsync(command, oldOrder, newOrder, returned, ct) : handedOver.Error;
    }

    /// <summary>The returned goods pay for the new ones as far as they go. Only the difference moves as money.</summary>
    private async Task<Result<SaveOutcome>> SettleAsync(
        ExchangeGoodsCommand command, Order oldOrder, Order newOrder, decimal returned, CancellationToken ct)
    {
        var credit = Math.Min(returned, newOrder.Total);
        var refund = await payments.RefundAsync(
            new ReturnRefund(oldOrder.Id, command.Id, newOrder.LocationId, command.CashShiftId, returned - credit, credit), ct);
        if (!refund.IsSuccess)
        {
            return refund.Error;
        }

        await debt.UpdateAsync(oldOrder, ct);
        await points.RecordSaleAsync(newOrder, ct);
        var payment = await counter.TakeAsync(newOrder, newOrder.Total - credit, command.Transfer, command.CashShiftId, command.CashReceived, ct, credit, giftCards: command.GiftCards);
        if (!payment.IsSuccess)
        {
            return payment.Error;
        }

        newOrder.UpdatePaymentStatus(payment.Value.Paid, payment.Value.Refunded);
        return SaveOutcome.Created;
    }
}
