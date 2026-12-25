using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Payments.Domain;
using AnyShop.Modules.Payments.Domain.CashShifts;
using AnyShop.Modules.Payments.Domain.GiftCards;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Payments.Application.Reports.GetMoneyReport;

internal sealed class GetMoneyReportQueryHandler(IReadDb db, ISettings settings, ICurrentAccess currentAccess, TimeProvider clock)
    : IQueryHandler<GetMoneyReportQuery, MoneyReport>
{
    public async Task<Result<MoneyReport>> HandleAsync(GetMoneyReportQuery query, CancellationToken ct)
    {
        if (ReportPeriod.Create(await BusinessCalendar.LoadAsync(settings, ct), query.From, query.To, clock.GetUtcNow()) is not { } period)
        {
            return ReportErrors.WrongPeriod;
        }

        var locationIds = currentAccess.Get().LocationIds;
        var shifts = await db.Query<CashShift>().Where(s => s.ClosedAt >= period.Start && s.ClosedAt < period.End)
            .Where(s => (query.LocationId == null || s.LocationId == query.LocationId) && (locationIds == null || locationIds.Contains(s.LocationId)))
            .OrderBy(s => s.ClosedAt).ToListAsync(ct);
        var isWhole = locationIds is null && query.LocationId is null;
        return new MoneyReport(period.From, period.To, period.Today, isWhole ? await GetMethodsAsync(period, ct) : null,
            shifts.ConvertAll(s => new ClosedShift(s.Id, s.LocationId, s.Register, s.OpenedAt, s.ClosedAt!.Value, s.ExpectedCash!.Value, s.CountedCash!.Value, s.Difference!.Value)), isWhole ? await GetGiftCardsAsync(period, ct) : null);
    }

    private async Task<IReadOnlyList<MoneyOfMethod>> GetMethodsAsync(ReportPeriod period, CancellationToken ct)
    {
        // An exchange moves no money. It only shows up in the sales. Neither does a gift card, except when somebody buys it.
        var received = await db.Query<Payment>().Where(p => p.CreatedAt >= period.Start && p.CreatedAt < period.End && p.Method != PaymentMethod.Exchange && p.Method != PaymentMethod.GiftCard)
            .GroupBy(p => p.Method).Select(g => new { g.Key, Amount = g.Sum(p => p.Amount) }).ToDictionaryAsync(g => g.Key, g => g.Amount, ct);
        var paidBack = await db.Query<Refund>().Where(r => r.CreatedAt >= period.Start && r.CreatedAt < period.End && r.Method != PaymentMethod.Exchange && r.Method != PaymentMethod.GiftCard)
            .GroupBy(r => r.Method).Select(g => new { g.Key, Amount = g.Sum(r => r.Amount) }).ToDictionaryAsync(g => g.Key, g => g.Amount, ct);
        var sold = await Moves(period).Where(m => m.Kind == GiftCardMoveKind.Sold).GroupBy(_ => 1).Select(g => new { Cash = g.Sum(m => m.Cash), Amount = g.Sum(m => m.Amount) }).SingleOrDefaultAsync(ct);
        var paidOut = -await Moves(period).Where(m => m.Kind == GiftCardMoveKind.PaidOut).SumAsync(m => m.Cash, ct);
        foreach (var (all, method, amount) in new[] { (received, PaymentMethod.Cash, sold?.Cash ?? 0), (received, PaymentMethod.BankTransfer, (sold?.Amount ?? 0) - (sold?.Cash ?? 0)), (paidBack, PaymentMethod.Cash, paidOut) })
        {
            if (amount != 0)
            {
                all[method] = all.GetValueOrDefault(method) + amount;
            }
        }

        return [.. received.Keys.Union(paidBack.Keys).Order().Select(m => new MoneyOfMethod(m.ToString(), received.GetValueOrDefault(m), paidBack.GetValueOrDefault(m)))];
    }

    private async Task<GiftCardFigures?> GetGiftCardsAsync(ReportPeriod period, CancellationToken ct)
    {
        var sums = await Moves(period).GroupBy(m => m.Kind).Select(g => new { g.Key, Amount = g.Sum(m => m.Amount) }).ToDictionaryAsync(g => g.Key, g => g.Amount, ct);
        return sums.Count == 0 ? null : new GiftCardFigures(sums.GetValueOrDefault(GiftCardMoveKind.Sold), -sums.GetValueOrDefault(GiftCardMoveKind.Spent) - sums.GetValueOrDefault(GiftCardMoveKind.GivenBack),
            -sums.GetValueOrDefault(GiftCardMoveKind.PaidOut));
    }

    private IQueryable<GiftCardMove> Moves(ReportPeriod period) => db.Query<GiftCardMove>().Where(m => m.CreatedAt >= period.Start && m.CreatedAt < period.End);
}
