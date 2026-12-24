using AnyShop.Common.Application;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Accounting.Contracts;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Payments.Domain.CashShifts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Payments.Application.CashShifts;

internal sealed class Drawers(ICashShiftRepository shifts, IReadDb db, ICurrentAccess access, ICurrentActor currentActor, IAuditLog audit, Currency currency, TimeProvider clock) : IDrawers
{
    public async Task<IReadOnlyList<OpenDrawer>> GetOpenAsync(CancellationToken ct)
    {
        var locationIds = access.Get().LocationIds;
        var open = await db.Query<CashShift>().Where(s => s.ClosedAt == null && (locationIds == null || locationIds.Contains(s.LocationId))).OrderBy(s => s.OpenedAt).ToListAsync(ct);
        var drawers = new List<OpenDrawer>();
        foreach (var shift in open)
        {
            drawers.Add(new OpenDrawer(shift.Id, shift.LocationId, shift.Register, (await shifts.GetCashFlowAsync(shift, ct)).Expected));
        }

        return drawers;
    }

    public async Task<bool> CanUseAsync(Guid cashShiftId, CancellationToken ct) =>
        await db.Query<CashShift>().SingleOrDefaultAsync(s => s.Id == cashShiftId, ct) is { } shift && access.Get().CanUse(shift.LocationId);

    public async Task<Result> MoveAsync(Guid id, Guid cashShiftId, decimal amount, string reason, CancellationToken ct)
    {
        if (await shifts.LockAsync(cashShiftId, ct) is not { } shift || !access.Get().CanUse(shift.LocationId))
        {
            return CashShiftErrors.NotFound;
        }

        if (!shift.IsOpen)
        {
            return CashShiftErrors.Closed;
        }

        if (amount < 0 && (await shifts.GetCashFlowAsync(shift, ct)).Expected is var expected && expected < -amount)
        {
            return CashShiftErrors.NotEnoughCash(expected);
        }

        shifts.Add(CashMovement.Create(id, cashShiftId, amount < 0 ? CashMovementKind.Removed : CashMovementKind.Added, Math.Abs(amount), reason, currentActor.Get(),
            RequestFingerprint.Of(new { cashShiftId, amount, reason }), clock.GetUtcNow()));
        if (amount < 0)
        {
            // The same as taking it out by hand.
            audit.Record(new AuditEvent("cash.removed", "Cash shift", shift.Id.ToString(), $"Took {DecimalText.Format(-amount)} {currency.Code} out of the cash register {shift.Register}: {reason}"));
        }

        return Result.Success;
    }
}
