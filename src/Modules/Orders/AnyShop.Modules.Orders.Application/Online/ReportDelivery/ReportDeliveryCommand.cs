using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Orders.Application.Online.ReportDelivery;

/// <summary>What happened to a shipment.</summary>
/// <param name="Collected">What the customer paid to the carrier, if it is not what the carrier was told to collect.</param>
/// <param name="Reason">Why the customer did not get the goods. Only for a failed delivery.</param>
/// <param name="CourierId">Who of the shop tries it again, if it is somebody else than before.</param>
/// <remarks>Whoever delivers can only do it for the own deliveries.</remarks>
[Requires(Permission.ManageOnlineOrders, Permission.Deliver)]
public sealed record ReportDeliveryCommand(Guid ShipmentId, DeliveryReport? Report, string? Reason = null, decimal? Collected = null, Guid? CourierId = null) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"shipment:{ShipmentId}";
}

public enum DeliveryReport
{
    /// <summary>The customer has the goods, and paid the carrier if that was agreed.</summary>
    Delivered,
    Failed,

    /// <summary>The carrier tries again.</summary>
    TryAgain,
}
