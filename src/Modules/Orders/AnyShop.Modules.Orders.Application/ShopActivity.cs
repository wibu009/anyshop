using AnyShop.Common.Application.Data;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Orders.Domain.Rules;
using AnyShop.Modules.Orders.Domain.Tabs;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application;

internal sealed class ShopActivity(IReadDb db, TimeProvider clock) : IShopActivity, IAccountFigures
{
    private const int Days = 30;
    private const int DaysUntilUsual = 7;

    public Task<bool> HasStartedAsync(CancellationToken ct) => db.Query<Order>().AnyAsync(ct);

    public async Task<decimal> GetAverageDayAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        // The last day is left out, because it is the one that somebody wants to compare.
        var (from, until) = (now.AddDays(-Days - 1), now.AddDays(-1));
        var sales = db.Query<Order>().Where(o => o.CreatedAt >= from && o.CreatedAt < until && o.Status != OrderStatus.Cancelled);
        if (await sales.MinAsync(o => (DateTimeOffset?)o.CreatedAt, ct) is not { } first || (until - first).TotalDays < DaysUntilUsual)
        {
            return 0;
        }

        return await sales.SumAsync(o => o.Total, ct) / (decimal)Math.Min(Days, Math.Ceiling((until - first).TotalDays));
    }

    public async Task<IReadOnlyList<AccountFigure>> GetAsync(Guid actorId, DateTimeOffset since, CancellationToken ct)
    {
        var orders = db.Query<Order>().Where(o => o.Actor.Id == actorId && o.CreatedAt >= since && o.Status != OrderStatus.Cancelled);
        var sold = await orders.GroupBy(_ => 1).Select(g => new { Count = g.Count(), Amount = g.Sum(o => o.Total) }).SingleOrDefaultAsync(ct);
        var given = (await GetDiscountsAsync(orders, ct)).SingleOrDefault();
        var taken = await db.Query<TabRemoval>().Where(r => r.Actor.Id == actorId && r.CreatedAt >= since).Select(r => r.Amount).ToListAsync(ct);
        return [new AccountFigure("Sales", sold?.Count ?? 0, sold?.Amount ?? 0), new AccountFigure("Discounts by hand", given?.Count ?? 0, given?.Amount ?? 0),
            new AccountFigure("Taken off tabs", taken.Count, taken.Sum())];
    }

    public async Task<IReadOnlyList<GivenAway>> GetGivenAwayAsync(DateTimeOffset since, CancellationToken ct)
    {
        var removals = await db.Query<TabRemoval>().Where(r => r.CreatedAt >= since).Select(r => new { r.Actor, r.Amount }).ToListAsync(ct);
        return
        [
            .. await GetDiscountsAsync(db.Query<Order>().Where(o => o.CreatedAt >= since && o.Status != OrderStatus.Cancelled), ct),
            .. removals.GroupBy(r => r.Actor).Select(g => new GivenAway("took things off tabs", g.Key, g.Count(), g.Sum(r => r.Amount))),
        ];
    }

    /// <summary>Only what somebody decided, with or without a reason. What a rule of the shop gives is the same for everybody.</summary>
    private async Task<IReadOnlyList<GivenAway>> GetDiscountsAsync(IQueryable<Order> orders, CancellationToken ct)
    {
        var byOrder = await orders.Where(o => o.Lines.Any(l => l.Discount + l.OrderDiscount > 0))
            .Select(o => new
            {
                o.Actor, All = o.Lines.Sum(l => l.Discount + l.OrderDiscount),
                ByRules = db.Query<OrderRule>().Where(r => r.OrderId == o.Id && r.Action != RuleAction.FreeDelivery).Sum(r => (decimal?)r.Amount) ?? 0,
            }).ToListAsync(ct);
        return [.. byOrder.Where(o => o.All > o.ByRules).GroupBy(o => o.Actor).Select(g => new GivenAway("gave discounts by hand", g.Key, g.Count(), g.Sum(o => o.All - o.ByRules)))];
    }
}
