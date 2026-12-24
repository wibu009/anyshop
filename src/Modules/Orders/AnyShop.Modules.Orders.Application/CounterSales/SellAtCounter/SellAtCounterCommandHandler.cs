using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Payments.Contracts;

namespace AnyShop.Modules.Orders.Application.CounterSales.SellAtCounter;

/// <summary>Saves the order, its payment and its stock movements together, or nothing at all.</summary>
internal sealed class SellAtCounterCommandHandler(
    IOrderRepository orders, CounterSeller seller, ICatalog catalog, IInventory inventory, IPayments payments, Currency currency)
    : ICommandHandler<SellAtCounterCommand, SaveOutcome>
{
    public async Task<Result<SaveOutcome>> HandleAsync(SellAtCounterCommand command, CancellationToken ct)
    {
        var sale = SaleContent.Create(command.Lines!, command.Discount, command.DiscountReason) with { ConfirmedRules = command.ConfirmedRules };
        var fingerprint = RequestFingerprint.Of(new
        {
            command.LocationId, Lines = sale.SortedLines, command.ExpectedTotal, sale.Discount, sale.DiscountReason, command.CashShiftId,
            command.CashReceived,
        });
        if (await orders.FindAsync(command.Id, ct) is { } existing)
        {
            return RequestFingerprint.Compare(existing.Fingerprint, fingerprint);
        }

        var location = await inventory.CheckLocationAsync(command.LocationId, ct);
        if (!location.IsSuccess)
        {
            return location.Error;
        }

        var variants = await catalog.LockVariantsAsync(sale.VariantIds, ct);
        if (!variants.IsSuccess)
        {
            return variants.Error;
        }

        var taken = await seller.TakeOrderAsync(command.Id, command.LocationId, sale, variants.Value, null, fingerprint, ct);
        if (!taken.IsSuccess)
        {
            return taken.Error;
        }

        var order = taken.Value;
        if (order.Total != command.ExpectedTotal)
        {
            return OrderErrors.TotalChanged(order.Total, command.ExpectedTotal!.Value, currency.Code);
        }

        var handedOver = await seller.HandOverAsync(order, variants.Value, ct);
        if (!handedOver.IsSuccess)
        {
            return handedOver.Error;
        }

        var balance = await payments.RecordSaleAsync(
            new SalePayment(order.Id, order.LocationId, command.CashShiftId, order.Total, CashReceived: command.CashReceived), ct);
        if (!balance.IsSuccess)
        {
            return balance.Error;
        }

        order.UpdatePaymentStatus(balance.Value.Paid, balance.Value.Refunded);
        return SaveOutcome.Created;
    }
}
