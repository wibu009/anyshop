using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Orders.Domain.Orders;

namespace AnyShop.Modules.Orders.Application.Online;

/// <summary>What a customer can expect of an order now. The list, the page of the order and the customer all read it from here.</summary>
/// <param name="Days">Empty if there is nothing to wait for, or if nobody promised a day.</param>
/// <param name="IsReady">The goods wait for the customer, so nobody is late but the customer.</param>
internal sealed record Expectation(ExpectedDays? Days, bool IsReady, bool IsLate)
{
    /// <param name="steps">Those of this order.</param>
    public static Expectation Of(Order order, IEnumerable<DeliveryStep> steps, DateOnly today)
    {
        if (!order.IsExpected)
        {
            return new Expectation(null, IsReady: false, IsLate: false);
        }

        if (order.Delivery == DeliveryMethod.Pickup
            && steps.Where(s => s.Kind is DeliveryStepKind.Packed or DeliveryStepKind.Delayed).MaxBy(s => s.At)?.Kind == DeliveryStepKind.Packed)
        {
            return new Expectation(null, IsReady: true, IsLate: false);
        }

        return new Expectation(order is { ArriveFrom: { } from, ArriveUntil: { } until } ? new ExpectedDays(from, until) : null, IsReady: false, IsLate: order.ArriveUntil < today);
    }
}
