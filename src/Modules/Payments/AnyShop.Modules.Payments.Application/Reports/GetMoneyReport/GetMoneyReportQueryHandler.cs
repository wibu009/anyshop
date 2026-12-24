using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Payments.Domain;
using AnyShop.Modules.Payments.Domain.CashShifts;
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
        return new MoneyReport(period.From, period.To, period.Today, locationIds is null && query.LocationId is null ? await GetMethodsAsync(period, ct) : null,
            shifts.ConvertAll(s => new ClosedShift(s.Id, s.LocationId, s.Register, s.OpenedAt, s.ClosedAt!.Value, s.ExpectedCash!.Value, s.CountedCash!.Value, s.Difference!.Value)));
    }

    private async Task<IReadOnlyList<MoneyOfMethod>> GetMethodsAsync(ReportPeriod period, CancellationToken ct)
    {
        // An exchange moves no money. It only shows up in the sales.
        var received = await db.Query<Payment>().Where(p => p.CreatedAt >= period.Start && p.CreatedAt < period.End && p.Method != PaymentMethod.Exchange)
            .GroupBy(p => p.Method).Select(g => new { g.Key, Amount = g.Sum(p => p.Amount) }).ToDictionaryAsync(g => g.Key, g => g.Amount, ct);
        var paidBack = await db.Query<Refund>().Where(r => r.CreatedAt >= period.Start && r.CreatedAt < period.End && r.Method != PaymentMethod.Exchange)
            .GroupBy(r => r.Method).Select(g => new { g.Key, Amount = g.Sum(r => r.Amount) }).ToDictionaryAsync(g => g.Key, g => g.Amount, ct);
        return [.. received.Keys.Union(paidBack.Keys).Order().Select(m => new MoneyOfMethod(m.ToString(), received.GetValueOrDefault(m), paidBack.GetValueOrDefault(m)))];
    }
}
