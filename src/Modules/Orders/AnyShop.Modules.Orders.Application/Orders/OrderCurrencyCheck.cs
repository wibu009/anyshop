using AnyShop.Common.Application;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain;
using AnyShop.Modules.Orders.Domain.Orders;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Orders;

/// <summary>The currency cannot change after the first order (rule 1.1).</summary>
internal sealed class OrderCurrencyCheck(IReadDb db, Currency currency) : IStartupTask
{
    public async Task RunAsync(CancellationToken ct)
    {
        var used = await db.Query<Order>().Where(o => o.Currency != currency.Code).Select(o => o.Currency).FirstOrDefaultAsync(ct);
        if (used is not null)
        {
            throw new InvalidOperationException(
                $"Shop:Currency is {currency.Code}, but this shop already has orders in {used}. The currency cannot change after the first order.");
        }
    }
}
