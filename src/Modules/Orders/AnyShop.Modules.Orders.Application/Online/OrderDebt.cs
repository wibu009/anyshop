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
internal sealed class OrderDebt(IReadDb db, IPayments payments)
{
    public async Task<decimal> GetAsync(Order order, CancellationToken ct)
    {
        var balance = await payments.GetBalanceAsync(order.Id, ct);
        var returned = await db.Query<Return>().Where(r => r.OrderId == order.Id).SelectMany(r => r.Lines).SumAsync(l => l.Amount, ct);
        return order.Owes(balance.Paid, balance.Refunded, returned);
    }
}
