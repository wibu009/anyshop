using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Payments.Application.CashShifts.OpenCashShift;

/// <param name="Id">Chosen by the client, so it can repeat the command safely (rule 5.9).</param>
/// <param name="Register">The name of the drawer. Shops with one drawer can leave it out.</param>
[Requires(Permission.ManageCash)]
public sealed record OpenCashShiftCommand(Guid Id, Guid LocationId, string? Register, decimal? OpeningFloat)
    : ICommand<SaveOutcome>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"cash-shift:{Id}";
}
