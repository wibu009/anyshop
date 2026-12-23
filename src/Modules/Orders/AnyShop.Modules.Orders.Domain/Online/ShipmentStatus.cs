namespace AnyShop.Modules.Orders.Domain.Online;

public enum ShipmentStatus
{
    OnTheWay,
    Delivered,

    /// <summary>The customer did not take the goods. They are on the way back to the shop.</summary>
    Failed,
    CameBack,
}
