using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Payments.Application.CashShifts.CloseCashShift;

/// <param name="CountedCash">What a person counted in the drawer.</param>
[Requires(Permission.ManageCash)]
public sealed record CloseCashShiftCommand(Guid Id, decimal? CountedCash, string? Note) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"cash-shift:{Id}";
}
