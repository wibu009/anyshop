using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Modules.Payments.Domain.CashShifts;

namespace AnyShop.Modules.Payments.Application.CashShifts.MoveCash;

/// <param name="Id">Chosen by the client, so it can repeat the command safely (rule 5.9).</param>
[Requires(Permission.ManageCash)]
[PausedInEmergency]
public sealed record MoveCashCommand(Guid Id, Guid CashShiftId, CashMovementKind? Kind, decimal? Amount, string? Reason)
    : ICommand<SaveOutcome>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"cash-movement:{Id}";
}
