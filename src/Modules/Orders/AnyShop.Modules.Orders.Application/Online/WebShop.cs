using AnyShop.Modules.Configuration.Contracts;

namespace AnyShop.Modules.Orders.Application.Online;

/// <summary>How the web shop delivers and takes money.</summary>
public static class WebShop
{
    private const string Group = "Web shop";

    public static readonly YesNoSetting Delivery = new("web-delivery", Group, "Deliver orders", "Customers can have their order delivered.", true);

    public static readonly YesNoSetting Pickup = new("web-pickup", Group, "Pick up in the shop", "Customers can collect their order.", true);

    public static readonly YesNoSetting PayOnReceipt = new("web-pay-on-receipt", Group, "Pay on delivery",
        "Customers pay cash to the carrier, or at the counter when they collect the order.", true);

    public static readonly YesNoSetting PayByTransfer = new("web-pay-by-transfer", Group, "Pay by bank transfer",
        "Customers pay in advance. The owner sets the bank account on the page \"Security\"; without one, this choice does not appear.", true);

    public static readonly YesNoSetting PayOnline = new("web-pay-online", Group, "Pay online",
        "Customers pay with a card or an app before the shop sends anything. It appears once the owner has turned on a payment gateway.", true);

    public static readonly NumberSetting DeliveryFee = new("web-delivery-fee", Group, "Delivery fee",
        "In the currency of the shop, for every order that is delivered.", 0, 0, 10_000_000);

    public static readonly NumberSetting FreeDeliveryFrom = new("web-free-delivery-from", Group, "Free delivery from",
        "Orders of at least this amount are delivered free. 0 means never.", 0, 0, 1_000_000_000);

    public static readonly NumberSetting HoursToPay = new("web-hours-to-pay", Group, "Hours to pay",
        "An order that is paid by bank transfer keeps its goods this long. After that it is cancelled.", 24, 1, 720);

    public static readonly NumberSetting MinutesToPay = new("web-minutes-to-pay", Group, "Minutes to pay online",
        "An order that is paid with a payment gateway keeps its goods this long. After that it is cancelled.", 60, 15, 1440);

    public static readonly NumberSetting HoursToConfirm = new("web-hours-to-confirm", Group, "Hours to confirm",
        "An order that is paid on delivery ends after this time, unless someone in the shop keeps or sends it. This frees goods that were ordered as a joke. "
        + "0 means that these orders stay until someone cancels them.", 0, 0, 720);

    internal static readonly IReadOnlyList<SettingDefinition> Settings =
        [Delivery, Pickup, PayOnReceipt, PayByTransfer, PayOnline, DeliveryFee, FreeDeliveryFrom, HoursToPay, MinutesToPay, HoursToConfirm];
}
