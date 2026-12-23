using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Modules.Orders.Application.Returns;

namespace AnyShop.Modules.Orders.Application.Online.ReceiveFailedDelivery;

/// <summary>
/// The goods of a failed delivery are back in the shop. Only now they return to stock (rule 6.8). The order is over;
/// money that the customer paid in advance is then owed to them.
/// </summary>
/// <param name="Id">The ID of the return, chosen by the client.</param>
/// <param name="Lines">The condition of every piece.</param>
[Requires(Permission.ManageOnlineOrders)]
public sealed record ReceiveFailedDeliveryCommand(Guid Id, Guid ShipmentId, List<ReturnLineInput>? Lines) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"return:{Id}";
}
