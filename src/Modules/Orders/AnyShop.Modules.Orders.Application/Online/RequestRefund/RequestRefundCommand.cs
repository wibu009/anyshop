using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Orders.Application.Online.RequestRefund;

/// <summary>Asks for money to go back to the customer's bank account. Someone else approves it (rule 6.6).</summary>
/// <param name="Id">Chosen by the client.</param>
[Requires(Permission.ConfirmPayments)]
public sealed record RequestRefundCommand(Guid Id, Guid OrderId, decimal? Amount, string? Destination) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"refund:{Id}";
}
