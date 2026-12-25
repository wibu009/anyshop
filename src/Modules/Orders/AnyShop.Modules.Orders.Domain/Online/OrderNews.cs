namespace AnyShop.Modules.Orders.Domain.Online;

/// <summary>What a customer wants to know about an order.</summary>
public enum OrderNews
{
    Placed,
    Paid,
    ReadyForPickup,
    Sent,
    Delivered,
    Cancelled,
    Refunded,
}
