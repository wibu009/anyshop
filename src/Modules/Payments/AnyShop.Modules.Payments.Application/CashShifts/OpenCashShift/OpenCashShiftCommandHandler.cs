using AnyShop.Common.Application;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Payments.Domain.CashShifts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Payments.Application.CashShifts.OpenCashShift;

internal sealed class OpenCashShiftCommandHandler(
    ICashShiftRepository shifts, IInventory inventory, IUnitOfWork unitOfWork, ICurrentActor currentActor, Currency currency,
    TimeProvider clock) : ICommandHandler<OpenCashShiftCommand, SaveOutcome>
{
    private const string DefaultRegister = "Main";

    public async Task<Result<SaveOutcome>> HandleAsync(OpenCashShiftCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        RequestFingerprint.CheckId(checks, command.Id);
        var register = checks.OptionalText(command.Register, "register", "The cash register", 50) ?? DefaultRegister;
        currency.CheckUnitAmount(checks, command.OpeningFloat, "openingFloat", "The cash in the drawer");
        if (checks.Error is { } error)
        {
            return error;
        }

        var fingerprint = Fingerprint(command.LocationId, register, command.OpeningFloat!.Value);
        if (await shifts.FindAsync(command.Id, ct) is { } existing)
        {
            return RequestFingerprint.Compare(Fingerprint(existing.LocationId, existing.Register, existing.OpeningFloat), fingerprint);
        }

        var location = await inventory.CheckLocationAsync(command.LocationId, ct);
        if (!location.IsSuccess)
        {
            return location.Error;
        }

        shifts.Add(CashShift.Open(
            command.Id, command.LocationId, register, command.OpeningFloat.Value, currentActor.Get(), clock.GetUtcNow()));
        try
        {
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (UniqueConstraintException e) when (e.Constraint == UniqueConstraints.OpenRegister)
        {
            return CashShiftErrors.RegisterInUse(register);
        }

        return SaveOutcome.Created;
    }

    private static string Fingerprint(Guid locationId, string register, decimal openingFloat) =>
        RequestFingerprint.Of(new { locationId, register, openingFloat });
}
