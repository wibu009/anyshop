using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Orders.Application.Online.RequestRefund;

/// <summary>Asks for money to go back to the customer's bank account. Someone else approves it (rule 6.6).</summary>
/// <param name="Id">Chosen by the client.</param>
/// <remarks>Whoever takes goods back at the counter writes down the account, because the customer is only there now.</remarks>
[Requires(Permission.ConfirmPayments, Permission.TakeReturns)]
[PausedInEmergency]
public sealed record RequestRefundCommand(Guid Id, Guid OrderId, decimal? Amount, string? Destination) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"refund:{Id}";
}
