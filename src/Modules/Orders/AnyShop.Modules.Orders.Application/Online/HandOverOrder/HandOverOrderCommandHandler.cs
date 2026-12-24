using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Payments.Contracts;

namespace AnyShop.Modules.Orders.Application.Online.HandOverOrder;

internal sealed class HandOverOrderCommandHandler(OnlineDesk desk, IPayments payments, OrderDebt debt, Currency currency, ISettings settings, TimeProvider clock)
    : ICommandHandler<HandOverOrderCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(HandOverOrderCommand command, CancellationToken ct)
    {
        var locked = await desk.LockAsync(command.OrderId, ct);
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

        var balance = await payments.RecordSaleAsync(
            new SalePayment(order.Id, order.LocationId, command.CashShiftId, due, CashReceived: due > 0 ? command.CashReceived : null), ct);
        if (!balance.IsSuccess)
        {
            return balance.Error;
        }

        await debt.UpdateAsync(order, ct);
        return order.Id;
    }
}
