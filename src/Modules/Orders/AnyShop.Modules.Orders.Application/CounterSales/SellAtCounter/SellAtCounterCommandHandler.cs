using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Orders.Application.Customers;
using AnyShop.Modules.Orders.Application.Repairs;
using AnyShop.Modules.Orders.Application.Tabs;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Orders.Domain.Repairs;

namespace AnyShop.Modules.Orders.Application.CounterSales.SellAtCounter;

/// <summary>Saves the order, its payment and its stock movements together, or nothing at all.</summary>
internal sealed class SellAtCounterCommandHandler(
    PointsDesk points, IOrderRepository orders, CounterSeller seller, ICatalog catalog, IInventory inventory, CustomerDesk customers, CounterPayments payments, TabDesk tabs, RepairDesk repairs, IRepairRepository repairRepository, Currency currency)
    : ICommandHandler<SellAtCounterCommand, SaveOutcome>
{
    public async Task<Result<SaveOutcome>> HandleAsync(SellAtCounterCommand command, CancellationToken ct)
    {
        var sale = SaleContent.Create(command.Lines!, command.Discount, command.DiscountReason) with { ConfirmedRules = command.ConfirmedRules, Code = command.Code, CustomerId = command.CustomerId, Points = command.Points ?? 0 };
        var fingerprint = RequestFingerprint.Of(new
        {
            command.LocationId, Lines = sale.SortedLines, command.ExpectedTotal, sale.Discount, sale.DiscountReason, command.CashShiftId,
            command.CashReceived, command.Transfer, command.CustomerId, command.PaidLater, command.Code, command.TabId, command.GiftCards, command.Points, command.RepairId,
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

        var paidLater = command.PaidLater ?? 0;
        if (command.CustomerId is { } buyer && await customers.CheckAsync(buyer, paidLater, ct) is { IsSuccess: false } refused)
        {
            return refused.Error;
        }

        Repair? repair = null;
        if (command.RepairId is { } repairId)
        {
            var ready = await repairs.LockForSaleAsync(repairId, command.LocationId, ct);
            if (!ready.IsSuccess)
            {
                return ready.Error;
            }

            if (await repairRepository.IsStepTakenAsync(command.Id, repairId, ct))
            {
                return RequestFingerprint.Reused;
            }

            repair = ready.Value;
        }

        var filled = await tabs.FillInAsync(command.TabId, command.LocationId, sale, isForReal: true, ct);
        if (!filled.IsSuccess)
        {
            return filled.Error;
        }

        (var tab, sale) = filled.Value;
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

        if (command.CustomerId is { } customerId)
        {
            order.SellTo(customerId, paidLater);
        }

        if (tab is not null)
        {
            order.Settles(tab.Id);
            tab.Settle(sale.Lines.Where(l => l.TabLineId is not null).Select(l => (l.TabLineId!.Value, l.Quantity!.Value)), order.CreatedAt);
        }

        var handedOver = await seller.HandOverAsync(order, variants.Value, ct, tab?.OpenedAt);
        if (!handedOver.IsSuccess)
        {
            return handedOver.Error;
        }

        await points.RecordSaleAsync(order, ct);
        var balance = await payments.TakeAsync(order, order.Total - paidLater, command.Transfer, command.CashShiftId, command.CashReceived, ct, giftCards: command.GiftCards);
        if (!balance.IsSuccess)
        {
            return balance.Error;
        }

        order.UpdatePaymentStatus(balance.Value.Paid, balance.Value.Refunded);
        if (repair?.Close(command.Id, isRepaired: true, order.Id, reason: null, order.Actor, order.CreatedAt) is { IsSuccess: false } failed)
        {
            return failed.Error;
        }

        return SaveOutcome.Created;
    }
}
