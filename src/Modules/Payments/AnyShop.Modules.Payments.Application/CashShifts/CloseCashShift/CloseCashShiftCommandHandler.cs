using AnyShop.Common.Application;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Payments.Domain.CashShifts;

namespace AnyShop.Modules.Payments.Application.CashShifts.CloseCashShift;

internal sealed class CloseCashShiftCommandHandler(
    ICashShiftRepository shifts, ICurrentAccess access, IAuditLog audit, ICurrentActor currentActor, Currency currency, TimeProvider clock)
    : ICommandHandler<CloseCashShiftCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(CloseCashShiftCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        currency.CheckUnitAmount(checks, command.CountedCash, "countedCash", "The counted cash");
        var note = checks.OptionalText(command.Note, "note", "Note", 500);
        if (checks.Error is { } error)
        {
            return error;
        }

        if (await shifts.LockAsync(command.Id, ct) is not { } shift || !access.Get().CanUse(shift.LocationId))
        {
            return CashShiftErrors.NotFound;
        }

        // The same answer for a request that is repeated after a lost connection.
        if (!shift.IsOpen && shift.CountedCash == command.CountedCash && shift.ClosingNote == note)
        {
            return shift.Id;
        }

        var flow = await shifts.GetCashFlowAsync(shift, ct);
        var closed = shift.Close(command.CountedCash!.Value, flow.Expected, note, currentActor.Get(), clock.GetUtcNow());
        if (!closed.IsSuccess)
        {
            return closed.Error;
        }

        audit.Record(new AuditEvent("cash-shift.closed", "Cash shift", shift.Id.ToString(),
            $"Closed the cash register {shift.Register}, difference {DecimalText.Format(shift.Difference!.Value)}")
        {
            After = new { flow.Expected, Counted = shift.CountedCash, shift.Difference, Note = note },
        });
        return shift.Id;
    }
}
