using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Inventory.Domain.Counts;

public static class CountErrors
{
    public static readonly Error NotFound = Error.NotFound("This stock count does not exist.");

    public static readonly Error NothingToCount = Error.Conflict("nothing_to_count", "There is nothing to count at this location yet.");

    public static readonly Error AlreadyOpen = Error.Conflict("count_open",
        "A stock count is already open at this location. Several people can work on it together. Finish or cancel it before you start another one.");

    public static readonly Error NotInCount = Error.InvalidField("lines", "A product is not part of this count.");

    public static Error Closed(CountStatus status) => Error.Conflict(
        "count_closed", $"This stock count is already {(status == CountStatus.Posted ? "posted" : "cancelled")}.");

    public static Error Impossible(string product, decimal onHand, decimal difference) => Error.Conflict("count_impossible",
        $"The count of \"{product}\" would take {DecimalText.Format(-difference)} away, but only {DecimalText.Format(onHand)} are left. Count it again.");

    public static Error OnItsWay(string product) => Error.Conflict("transfer_open",
        $"There is more of \"{product}\" than expected, and some of it is on its way to this location. Receive it on the page \"Move goods\", and then count it again.");

    public static Error UnknownSerial(string product, string serial) => Error.Conflict("serial_unknown",
        $"The serial number {serial} was counted, but \"{product}\" has no such piece in stock here. Receive it first, or remove it from the count.");

    public static Error TrackingChanged(string product) => Error.Conflict("tracking_changed",
        $"The way \"{product}\" is counted changed after this stock count started. Cancel the count and start a new one.");
}
