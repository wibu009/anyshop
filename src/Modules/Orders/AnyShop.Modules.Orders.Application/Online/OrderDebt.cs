using AnyShop.Common.Application.Data;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Orders.Domain.Returns;
using AnyShop.Modules.Payments.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Online;

/// <summary>
/// What the shop owes a customer: money for goods that came back, for a cancelled order, or that was too much
/// (rules 6.4 and 7.3).
/// </summary>
internal sealed class OrderDebt(IReadDb db, IPayments payments, DeliveryDates dates)
{
    /// <summary>
    /// Call it after every change of money or goods, when the change is saved and the order is still locked. So orders
    /// with a debt stay in the work list until the money is paid back.
    /// </summary>
    public async Task UpdateAsync(Order order, CancellationToken ct)
    {
        var balance = await payments.GetBalanceAsync(order.Id, ct);
        var waitedForMoney = order.IsWaitingForMoney;
        order.UpdatePaymentStatus(balance.Paid, balance.Refunded);
        if (order.TellsCustomer)
        {
            order.TellPaidBack(await payments.GetPaidBackAsync(order.Id, ct));
        }

        if (waitedForMoney && order is { IsExpected: true, Delivery: { } delivery })
        {
            // Nobody prepares goods before the money is there, so the days begin now. A later day that the shop promised stays.
            var days = await dates.ForOrderAsync(delivery, ct, order.WaitsFor);
            if (order.ArriveUntil is null || days.Until > order.ArriveUntil)
            {
                order.Expect(days.From, days.Until);
            }
        }

        order.UpdateOwed(balance.Paid, balance.Refunded,
            await db.Query<Return>().Where(r => r.OrderId == order.Id).SelectMany(r => r.Lines).SumAsync(l => l.Amount, ct));
    }
}
