using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Payments.Domain.CashShifts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Payments.Application.CashShifts.GetCashShifts;

internal sealed class GetCashShiftsQueryHandler(IReadDb db, IActorNames actorNames, ICurrentAccess access)
    : IQueryHandler<GetCashShiftsQuery, IReadOnlyList<CashShiftSummaryResponse>>
{
    private const int PageSize = 100;

    public async Task<Result<IReadOnlyList<CashShiftSummaryResponse>>> HandleAsync(GetCashShiftsQuery query, CancellationToken ct)
    {
        var locationIds = access.Get().LocationIds;
        var shifts = db.Query<CashShift>().Where(s => locationIds == null || locationIds.Contains(s.LocationId));
        // What a closed drawer held is only for people who manage cash. Others need to know which ones are open.
        if (query.OpenOnly || !access.Get().Has(Permission.ManageCash))
        {
            shifts = shifts.Where(s => s.ClosedAt == null);
        }

        if (query.Before is { } lastId)
        {
            var lastTime = await db.Query<CashShift>().Where(s => s.Id == lastId).Select(s => s.OpenedAt).SingleOrDefaultAsync(ct);
            shifts = shifts.Where(s => s.OpenedAt < lastTime || (s.OpenedAt == lastTime && s.Id.CompareTo(lastId) < 0));
        }

        var page = await shifts.OrderByDescending(s => s.OpenedAt).ThenByDescending(s => s.Id).Take(PageSize).ToListAsync(ct);
        var names = await actorNames.LoadAsync(page.Select(s => s.OpenedBy), ct);
        return page.ConvertAll(s => new CashShiftSummaryResponse(s.Id, s.LocationId, s.Register, s.IsOpen, s.OpenedAt, names[s.OpenedBy],
            s.ClosedAt, s.ExpectedCash, s.CountedCash, s.Difference));
    }
}
