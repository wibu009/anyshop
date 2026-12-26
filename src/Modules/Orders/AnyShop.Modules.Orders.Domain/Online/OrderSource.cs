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
    /// <summary>A message on TikTok, and not its shop.</summary>
    TikTok,
    InPerson,
    Other,

    /// <summary>These two come from a marketplace by themselves (rule 5.27).</summary>
    Shopee,
    TikTokShop,
}
