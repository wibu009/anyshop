namespace AnyShop.Modules.Orders.Domain.Online;

/// <summary>How an order reached the shop.</summary>
public enum OrderSource
{
    /// <summary>The customer ordered in the web shop. Every other order was taken by the staff.</summary>
    Web,
    Phone,
    Zalo,
    Facebook,
    Instagram,
    TikTok,
    InPerson,
    Other,
}
