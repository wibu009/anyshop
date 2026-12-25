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
        "In the currency of the shop, for every order that is delivered. A connected carrier can say it for every address instead.", 0, 0, 10_000_000);

    public static readonly NumberSetting FreeDeliveryFrom = new("web-free-delivery-from", Group, "Free delivery from",
        "Orders of at least this amount are delivered free. 0 means never.", 0, 0, 1_000_000_000);

    public static readonly YesNoSetting CarrierFee = new("web-carrier-fee", Group, "Customers pay the fee of the carrier",
        "If a carrier is connected, the web shop asks it what a delivery costs. Turn it off to take the delivery fee above for everybody. The day of arrival still comes from the carrier.", true);

    public static readonly NumberSetting PieceWeight = new("web-piece-weight", Group, "Weight of a piece",
        "In grams with its box, for products that do not have a weight of their own. Carriers charge by weight.", 300, 1, 1_000_000);

    public static readonly NumberSetting ParcelLength = new("web-parcel-length", Group, "Length of a parcel", "In centimeters. Carriers also charge for large parcels. You can change it for every order.", 20, 1, 200);

    public static readonly NumberSetting ParcelWidth = new("web-parcel-width", Group, "Width of a parcel", "In centimeters.", 15, 1, 200);

    public static readonly NumberSetting ParcelHeight = new("web-parcel-height", Group, "Height of a parcel", "In centimeters.", 10, 1, 200);

    public static readonly NumberSetting Deposit = new("web-deposit", Group, "Deposit in percent",
        "Customers can pay this part of the total in advance, and the rest when they get the goods. For goods that are not there yet, they have to pay at least this much. 0 turns it off.", 0, 0, 90);

    public static readonly NumberSetting HoursToPay = new("web-hours-to-pay", Group, "Hours to pay",
        "An order that is paid by bank transfer keeps its goods this long. After that it is cancelled.", 24, 1, 720);

    public static readonly NumberSetting MinutesToPay = new("web-minutes-to-pay", Group, "Minutes to pay online",
        "An order that is paid with a payment gateway keeps its goods this long. After that it is cancelled.", 60, 15, 1440);

    public static readonly NumberSetting HoursToConfirm = new("web-hours-to-confirm", Group, "Hours to confirm",
        "An order that is paid on delivery ends after this time, unless someone in the shop keeps or sends it. This frees goods that were ordered as a joke. "
        + "0 means that these orders stay until someone cancels them.", 0, 0, 720);

    public static readonly NumberSetting DaysToPrepare = new("web-days-to-prepare", Group, "Days to prepare an order",
        "Working days until an order leaves the shop, or is ready to be picked up. Customers see on which days they can expect it.", 1, 0, 60);

    public static readonly NumberSetting FewestDaysOnTheWay = new("web-days-on-the-way-from", Group, "Days on the way, at least",
        "Working days from the shop to the door, if everything goes well.", 1, 0, 60);

    public static readonly NumberSetting MostDaysOnTheWay = new("web-days-on-the-way-to", Group, "Days on the way, at most",
        "Working days that a delivery can take. After that, the order counts as late.", 3, 0, 60);

    public static readonly YesNoSetting WorksOnSundays = new("web-works-on-sundays", Group, "Sundays are working days",
        "Turn it off if nothing leaves the shop or arrives on Sundays.", true);

    public static readonly TextSetting MapTiles = new("web-map-tiles", Group, "Pictures of the map",
        "Where the maps for deliveries come from. The standard is the free server of OpenStreetMap, which is only meant for few visitors. "
        + "Enter the address of another server with {z}, {x} and {y} in it, or nothing for a map without streets.", "https://tile.openstreetmap.org/{z}/{x}/{y}.png", 300);

    internal static readonly IReadOnlyList<SettingDefinition> Settings =
        [Delivery, Pickup, PayOnReceipt, PayByTransfer, PayOnline, DeliveryFee, FreeDeliveryFrom, CarrierFee, PieceWeight, ParcelLength, ParcelWidth, ParcelHeight, Deposit, HoursToPay, MinutesToPay, HoursToConfirm,
            DaysToPrepare, FewestDaysOnTheWay, MostDaysOnTheWay, WorksOnSundays, MapTiles];
}
