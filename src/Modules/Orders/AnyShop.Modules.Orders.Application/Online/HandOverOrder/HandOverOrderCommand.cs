using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Modules.Orders.Application.CounterSales;

namespace AnyShop.Modules.Orders.Application.Online.HandOverOrder;

/// <summary>The customer picks the order up at the counter and pays what is still open.</summary>
/// <param name="ExpectedAmount">What the cashier asked for. Nothing happens if the server sees another amount.</param>
/// <param name="Transfer">What the customer sent to the bank account instead of paying cash.</param>
[Requires(Permission.ManageOnlineOrders)]
public sealed record HandOverOrderCommand(Guid OrderId, decimal? ExpectedAmount, Guid? CashShiftId = null, decimal? CashReceived = null,
    TransferPart? Transfer = null, List<CardPart>? GiftCards = null)
    : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"online:{OrderId}";
}
