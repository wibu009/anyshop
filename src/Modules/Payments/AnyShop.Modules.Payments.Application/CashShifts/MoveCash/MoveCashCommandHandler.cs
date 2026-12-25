using AnyShop.Common.Application;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Payments.Domain.CashShifts;

namespace AnyShop.Modules.Payments.Application.CashShifts.MoveCash;

internal sealed class MoveCashCommandHandler(
    ICashShiftRepository shifts, IEmergency emergency, ICurrentAccess access, ICurrentActor currentActor, IAuditLog audit, Currency currency, TimeProvider clock)
    : ICommandHandler<MoveCashCommand, SaveOutcome>
{
    public async Task<Result<SaveOutcome>> HandleAsync(MoveCashCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        RequestFingerprint.CheckId(checks, command.Id);
        checks.That(command.Kind is { } kind && Enum.IsDefined(kind), "kind", "Choose whether cash is added or removed.");
        currency.CheckUnitAmount(checks, command.Amount, "amount", "The amount");
        checks.That(command.Amount != 0, "amount", "The amount must be more than zero.");
        var reason = checks.Text(command.Reason, "reason", "The reason", 200);
        if (checks.Error is { } error)
        {
            return error;
        }

        var amount = command.Amount!.Value;
        var fingerprint = RequestFingerprint.Of(new { command.CashShiftId, Kind = command.Kind.ToString(), Amount = amount, reason });
        if (await shifts.FindMovementAsync(command.Id, ct) is { } existing)
        {
            return RequestFingerprint.Compare(existing.Fingerprint, fingerprint);
        }

        if (command.Kind == CashMovementKind.Removed && await emergency.IsStoppedAsync(ct))
        {
            // Change for the customers can still go in.
            return AccessErrors.Stopped;
        }

        if (await shifts.LockAsync(command.CashShiftId, ct) is not { } shift || !access.Get().CanUse(shift.LocationId))
        {
            return CashShiftErrors.NotFound;
        }

        if (!shift.IsOpen)
        {
            return CashShiftErrors.Closed;
        }

        if (command.Kind == CashMovementKind.Removed && (await shifts.GetCashFlowAsync(shift, ct)).Expected is var expected && expected < amount)
        {
            return CashShiftErrors.NotEnoughCash(expected);
        }

        shifts.Add(CashMovement.Create(
            command.Id, shift.Id, command.Kind!.Value, amount, reason, currentActor.Get(), fingerprint, clock.GetUtcNow()));
        if (command.Kind == CashMovementKind.Removed)
        {
            audit.Record(new AuditEvent("cash.removed", "Cash shift", shift.Id.ToString(),
                $"Took {DecimalText.Format(amount)} {currency.Code} out of the cash register {shift.Register}: {reason}"));
        }

        return SaveOutcome.Created;
    }
}
