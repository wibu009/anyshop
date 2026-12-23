using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Orders.Application.Online.HandOverOrder;

/// <summary>The customer picks the order up at the counter and pays what is still open in cash.</summary>
/// <param name="ExpectedAmount">What the cashier asked for. Nothing happens if the server sees another amount.</param>
[Requires(Permission.ManageOnlineOrders)]
public sealed record HandOverOrderCommand(Guid OrderId, decimal? ExpectedAmount, Guid? CashShiftId = null, decimal? CashReceived = null)
    : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"online:{OrderId}";
}
