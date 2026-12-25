using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Orders.Domain.Customers;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Orders.Domain.Rules;
using AnyShop.Modules.Orders.Domain.Tabs;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application;

internal sealed class ShopActivity(IReadDb db, ISettings settings, TimeProvider clock) : IShopActivity, IAccountFigures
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
        var used = await orders.Where(o => o.PointsDiscount > 0).GroupBy(_ => 1).Select(g => new { Count = g.Count(), Amount = g.Sum(o => o.PointsDiscount) }).SingleOrDefaultAsync(ct);
        var gifts = (await GetGiftsAsync(since, ct)).Where(g => g.Actor.Id == actorId).ToList();
        var taken = await db.Query<TabRemoval>().Where(r => r.Actor.Id == actorId && r.CreatedAt >= since).Select(r => r.Amount).ToListAsync(ct);
        return [new AccountFigure("Sales", sold?.Count ?? 0, sold?.Amount ?? 0), new AccountFigure("Discounts by hand", given?.Count ?? 0, given?.Amount ?? 0),
            new AccountFigure("Points of customers used", used?.Count ?? 0, used?.Amount ?? 0), new AccountFigure("Points given to customers", gifts.Count, gifts.Sum(g => g.Amount)),
            new AccountFigure("Taken off tabs", taken.Count, taken.Sum())];
    }

    public async Task<IReadOnlyList<GivenAway>> GetGivenAwayAsync(DateTimeOffset since, CancellationToken ct)
    {
        var removals = await db.Query<TabRemoval>().Where(r => r.CreatedAt >= since).Select(r => new { r.Actor, r.Amount }).ToListAsync(ct);
        var used = await db.Query<Order>().Where(o => o.CreatedAt >= since && o.Status != OrderStatus.Cancelled && o.PointsDiscount > 0).Select(o => new { o.Actor, o.PointsDiscount }).ToListAsync(ct);
        return
        [
            .. await GetDiscountsAsync(db.Query<Order>().Where(o => o.CreatedAt >= since && o.Status != OrderStatus.Cancelled), ct),
            // Whoever sells can use the points of anybody, so somebody has to notice when that happens a lot.
            .. used.GroupBy(o => o.Actor).Select(g => new GivenAway("used points of customers", g.Key, g.Count(), g.Sum(o => o.PointsDiscount))),
            .. (await GetGiftsAsync(since, ct)).GroupBy(g => g.Actor).Select(g => new GivenAway("gave points to customers", g.Key, g.Count(), g.Sum(p => p.Amount))),
            .. removals.GroupBy(r => r.Actor).Select(g => new GivenAway("took things off tabs", g.Key, g.Count(), g.Sum(r => r.Amount))),
        ];
    }

    /// <summary>Points that a person gave by hand, at what they are worth now.</summary>
    private async Task<IReadOnlyList<(Actor Actor, decimal Amount)>> GetGiftsAsync(DateTimeOffset since, CancellationToken ct)
    {
        var worth = await settings.GetAsync(OrderSettings.PointWorth, ct);
        var gifts = await db.Query<PointMove>().Where(m => m.Kind == PointMoveKind.Corrected && m.Points > 0 && m.CreatedAt >= since).Select(m => new { m.Actor, m.Points }).ToListAsync(ct);
        return gifts.ConvertAll(g => (g.Actor, g.Points * worth));
    }

    /// <summary>Only what somebody decided, with or without a reason. What a rule of the shop gives is the same for everybody, and points belong to the customer.</summary>
    private async Task<IReadOnlyList<GivenAway>> GetDiscountsAsync(IQueryable<Order> orders, CancellationToken ct)
    {
        var byOrder = await orders.Where(o => o.Lines.Any(l => l.Discount + l.OrderDiscount > 0))
            .Select(o => new
            {
                o.Actor, All = o.Lines.Sum(l => l.Discount + l.OrderDiscount),
                Points = o.PointsDiscount,
                ByRules = db.Query<OrderRule>().Where(r => r.OrderId == o.Id && r.Action != RuleAction.FreeDelivery).Sum(r => (decimal?)r.Amount) ?? 0,
            }).ToListAsync(ct);
        return [.. byOrder.Where(o => o.All > o.ByRules + o.Points).GroupBy(o => o.Actor).Select(g => new GivenAway("gave discounts by hand", g.Key, g.Count(), g.Sum(o => o.All - o.ByRules - o.Points)))];
    }
}
