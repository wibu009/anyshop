using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Orders.Application.CounterSales;
using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Orders.Domain.Orders;

namespace AnyShop.Modules.Orders.Application.Online.HandOverOrder;

internal sealed class HandOverOrderCommandHandler(OnlineDesk desk, CounterPayments payments, OrderDebt debt, Currency currency, ISettings settings, TimeProvider clock)
    : ICommandHandler<HandOverOrderCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(HandOverOrderCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        TransferPart.Check(checks, command.Transfer, currency);
        CardPart.Check(checks, command.GiftCards, currency);
        if (checks.Error is { } error)
        {
            return error;
        }

        var locked = await desk.LockOwnAsync(command.OrderId, ct);
        if (!locked.IsSuccess)
        {
            return locked.Error;
        }

        var order = locked.Value;
        if (order.Delivery != DeliveryMethod.Pickup)
        {
            return OnlineOrderErrors.ForDelivery;
        }

        // The answer to the first click got lost. The cash is in the drawer already.
        if (order.FulfillmentStatus == FulfillmentStatus.Fulfilled)
        {
            return order.Id;
        }

        var due = await desk.GetDueAsync(order, ct);
        if (due != command.ExpectedAmount)
        {
            return OrderErrors.TotalChanged(due, command.ExpectedAmount ?? 0, currency.Code);
        }

        var handedOver = order.HandToCustomer(clock.GetUtcNow(), (await BusinessCalendar.LoadAsync(settings, ct)).EndAfter);
        if (!handedOver.IsSuccess)
        {
            return handedOver.Error;
        }

        var taken = await desk.TakeOutAsync(order, ct);
        if (!taken.IsSuccess)
        {
            return taken.Error;
        }

        var balance = await payments.TakeAsync(order, due, command.Transfer, command.CashShiftId, command.CashReceived, ct, giftCards: command.GiftCards);
        if (!balance.IsSuccess)
        {
            return balance.Error;
        }

        await debt.UpdateAsync(order, ct);
        return order.Id;
    }
}
