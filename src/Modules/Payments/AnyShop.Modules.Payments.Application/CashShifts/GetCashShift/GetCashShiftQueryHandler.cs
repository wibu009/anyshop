using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Payments.Domain;
using AnyShop.Modules.Payments.Domain.CashShifts;
using AnyShop.Modules.Payments.Domain.GiftCards;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Payments.Application.CashShifts.GetCashShift;

internal sealed class GetCashShiftQueryHandler(IReadDb db, ICashShiftRepository shifts, IActorNames actorNames, ICurrentAccess access)
    : IQueryHandler<GetCashShiftQuery, CashShiftResponse>
{
    public async Task<Result<CashShiftResponse>> HandleAsync(GetCashShiftQuery query, CancellationToken ct)
    {
        if (await db.Query<CashShift>().SingleOrDefaultAsync(s => s.Id == query.Id, ct) is not { } shift || !access.Get().CanUse(shift.LocationId))
        {
            return CashShiftErrors.NotFound;
        }

        var movements = await db.Query<CashMovement>().Where(m => m.CashShiftId == shift.Id).OrderBy(m => m.CreatedAt).ToListAsync(ct);
        var names = await actorNames.LoadAsync(
            [shift.OpenedBy, .. shift.ClosedBy is null ? [] : new[] { shift.ClosedBy }, .. movements.Select(m => m.Actor)], ct);
        return new CashShiftResponse(shift.Id, shift.LocationId, shift.Register, shift.IsOpen, shift.OpenedAt, names[shift.OpenedBy],
            shift.ClosedAt, shift.ClosedBy is null ? null : names[shift.ClosedBy],
            CashFlowResponse.From(await shifts.GetCashFlowAsync(shift, ct)), shift.CountedCash, shift.Difference, shift.ClosingNote,
            movements.ConvertAll(m => new CashMovementResponse(m.Id, m.Kind.ToString(), m.Amount, m.Reason, m.CreatedAt, names[m.Actor])),
            await db.Query<Payment>().Where(p => p.CashShiftId == shift.Id && p.Method == PaymentMethod.BankTransfer).SumAsync(p => p.Amount, ct)
                + await db.Query<GiftCardMove>().Where(m => m.CashShiftId == shift.Id && m.Kind == GiftCardMoveKind.Sold).SumAsync(m => m.Amount - m.Cash, ct));
    }
}
