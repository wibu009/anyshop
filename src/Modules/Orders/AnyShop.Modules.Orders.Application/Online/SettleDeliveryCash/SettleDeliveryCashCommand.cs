using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Orders.Application.Online.SettleDeliveryCash;

/// <summary>A carrier paid out what it collected.</summary>
/// <param name="Id">Chosen by the client.</param>
/// <param name="Received">What arrived. The difference to the payments is usually the carrier's fee.</param>
/// <param name="CashShiftId">The drawer that got the cash. Empty if it went to the bank account.</param>
[Requires(Permission.ConfirmPayments)]
public sealed record SettleDeliveryCashCommand(Guid Id, List<Guid>? PaymentIds, decimal? Received, string? Note, Guid? CashShiftId = null) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"settlement:{Id}";
}
