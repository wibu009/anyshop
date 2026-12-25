using AnyShop.Common.Application.Data;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Payments.Domain;
using AnyShop.Modules.Payments.Domain.CashShifts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Payments.Application;

/// <summary>Money that people paid out of the shop. In an exchange, and back to a gift card, no money leaves.</summary>
internal sealed class PaidOut(IReadDb db) : IAccountFigures
{
    public async Task<IReadOnlyList<AccountFigure>> GetAsync(Guid actorId, DateTimeOffset since, CancellationToken ct)
    {
        var refunds = await db.Query<Refund>().Where(r => r.Actor.Id == actorId && r.CreatedAt >= since && r.Method != PaymentMethod.Exchange && r.Method != PaymentMethod.GiftCard)
            .GroupBy(_ => 1).Select(g => new { Count = g.Count(), Amount = g.Sum(r => r.Amount) }).SingleOrDefaultAsync(ct);
        var taken = await db.Query<CashMovement>().Where(m => m.Actor.Id == actorId && m.CreatedAt >= since && m.Kind == CashMovementKind.Removed)
            .GroupBy(_ => 1).Select(g => new { Count = g.Count(), Amount = g.Sum(m => m.Amount) }).SingleOrDefaultAsync(ct);
        return
        [
            new AccountFigure("Money paid back", refunds?.Count ?? 0, refunds?.Amount ?? 0),
            new AccountFigure("Cash taken out of a drawer", taken?.Count ?? 0, taken?.Amount ?? 0),
        ];
    }

    public async Task<IReadOnlyList<GivenAway>> GetGivenAwayAsync(DateTimeOffset since, CancellationToken ct)
    {
        var refunds = await db.Query<Refund>().Where(r => r.CreatedAt >= since && r.Method != PaymentMethod.Exchange && r.Method != PaymentMethod.GiftCard).Select(r => new { r.Actor, r.Amount }).ToListAsync(ct);
        return [.. refunds.GroupBy(r => r.Actor).Select(g => new GivenAway("paid money back", g.Key, g.Count(), g.Sum(r => r.Amount)))];
    }
}
