using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Orders.Application.Online.SendOrder;

/// <summary>Gives the goods to a carrier. They leave the stock now (rule 5.3).</summary>
/// <param name="Id">The ID of the shipment, chosen by the client.</param>
[Requires(Permission.ManageOnlineOrders)]
public sealed record SendOrderCommand(Guid Id, Guid OrderId, string? Carrier, string? TrackingCode) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"shipment:{Id}";
}
