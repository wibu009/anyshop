using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Orders.Domain.Online;

public static class OnlineOrderErrors
{
    public static readonly Error OfMarketplace = Error.Conflict("of_marketplace", "This order belongs to a marketplace. Send it, cancel it or take it back there, and it changes here by itself.");

    public static readonly Error NotOnline = Error.Conflict("not_online", "This order was sold at the counter.");

    public static readonly Error HandedOver = Error.Conflict(
        "handed_over", "The goods already left the shop, so this order cannot be cancelled. Take them back with a return.");

    public static readonly Error Closed = Error.Conflict("order_closed", "This order is already finished or cancelled.");

    public static readonly Error IsBooked = Error.Conflict(
        "carrier_booked", "A carrier comes for these goods. Cancel the pick-up first, so nobody waits for a parcel that does not exist.");

    public static readonly Error NotPaid = Error.Conflict(
        "not_paid", "The customer chose to pay in advance, and the money is not complete yet. Record the payment first.");

    public static readonly Error MissesGoods = Error.Conflict("misses_goods", "Some of the goods are not there yet, or belong to orders that came earlier.");

    public static readonly Error NotOnTheWay = Error.Conflict("not_on_the_way", "These goods are not on the way any more.");

    public static readonly Error OnTheWay = Error.Conflict(
        "on_the_way", "These goods are still with the carrier. Say first whether the delivery worked.");

    public static readonly Error NotHandedOver = Error.Conflict(
        "not_handed_over", "The customer does not have these goods yet, so they cannot come back. Cancel the order instead.");

    public static readonly Error ForPickup = Error.Conflict("for_pickup", "The customer picks this order up at the shop.");

    public static readonly Error ForDelivery = Error.Conflict("for_delivery", "This order is delivered. Send it with a carrier.");

    public static readonly Error MustComeBackComplete = Error.InvalidField(
        "lines", "After a failed delivery, say for every piece whether it can be sold again or is damaged.");

    public static readonly Error ShipmentNotFound = Error.NotFound("This shipment does not exist.");
}
