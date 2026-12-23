using AnyShop.Modules.Configuration.Contracts;

namespace AnyShop.Modules.Orders.Application.Online;

/// <summary>The feature and the settings of the web shop.</summary>
public static class WebShop
{
    public const string FeatureKey = "web-shop";
    private const string Group = "Web shop";

    public static readonly FeatureDefinition Feature = new(FeatureKey, "Web shop",
        "Customers can look at the products and order them on the internet. While it is off, nobody outside sees anything.", EnabledByDefault: false);

    public static readonly YesNoSetting Delivery = new("web-delivery", Group, "Deliver orders", "Customers can have their order delivered.", true);

    public static readonly YesNoSetting Pickup = new("web-pickup", Group, "Pick up in the shop", "Customers can collect their order.", true);

    public static readonly YesNoSetting PayOnReceipt = new("web-pay-on-receipt", Group, "Pay on delivery",
        "Customers pay cash to the carrier, or at the counter when they collect the order.", true);

    public static readonly YesNoSetting PayByTransfer = new("web-pay-by-transfer", Group, "Pay by bank transfer",
        "Customers pay in advance. The owner sets the bank account on the page \"Security\"; without one, this choice does not appear.", true);

    public static readonly NumberSetting DeliveryFee = new("web-delivery-fee", Group, "Delivery fee",
        "In the currency of the shop, for every order that is delivered.", 0, 0, 10_000_000);

    public static readonly NumberSetting FreeDeliveryFrom = new("web-free-delivery-from", Group, "Free delivery from",
        "Orders of at least this amount are delivered free. 0 means never.", 0, 0, 1_000_000_000);

    public static readonly NumberSetting HoursToPay = new("web-hours-to-pay", Group, "Hours to pay",
        "An order that is paid in advance keeps its goods this long. After that it is cancelled.", 24, 1, 720);

    public static readonly NumberSetting MaxPieces = new("web-max-pieces", Group, "Most pieces of one product",
        "In one order. It keeps one visitor from reserving the whole stock.", 10, 1, 1000);

    internal static readonly IReadOnlyList<SettingDefinition> Settings =
        [Delivery, Pickup, PayOnReceipt, PayByTransfer, DeliveryFee, FreeDeliveryFrom, HoursToPay, MaxPieces];
}
