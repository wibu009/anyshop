using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Orders.Domain.Orders;

public static class OrderErrors
{
    public static readonly Error NotFound = Error.NotFound("This order does not exist.");

    public static readonly Error LineNotFound = Error.NotFound("This order has no such product line.");

    public static readonly Error LateReturnNotAllowed = Error.Forbidden(
        "The time to return these goods is over. Only a person whose role allows it can make an exception.");

    public static Error AlreadyReturned(string productName) =>
        Error.Conflict("already_returned", $"\"{productName}\" was already returned.");

    public static Error OnlyWholePieces(string product) =>
        Error.InvalidField("lines", $"\"{product}\" is counted by pieces, so its quantity is a whole number, without dots or commas.");

    public static Error ReturnTooLarge(string productName, decimal left) =>
        Error.Conflict("return_too_large", $"Only {DecimalText.Format(left)} of \"{productName}\" can still come back.");

    public static Error TooLate(DateTimeOffset until) =>
        Error.Conflict("return_too_late", $"Goods of this order could come back until {until.UtcDateTime:yyyy-MM-dd HH:mm} UTC. Allow a late return to make an exception.");

    public static Error NotEnough(string productName, decimal left) => Error.Conflict("insufficient_stock",
        left > 0 ? $"Only {DecimalText.Format(left)} of \"{productName}\" are left." : $"\"{productName}\" is sold out.");

    public static Error TotalChanged(decimal total, decimal expected, string currency) =>
        Error.Conflict("total_changed",
            $"The total is now {DecimalText.Format(total)} {currency}, not {DecimalText.Format(expected)}. "
            + "A price has changed. Nothing was sold; check the new total and try again.");

    public static Error RefundChanged(decimal refund, decimal expected, string currency) =>
        Error.Conflict("refund_changed",
            $"The customer now gets {DecimalText.Format(refund)} {currency} back, not {DecimalText.Format(expected)}. "
            + "Somebody paid or returned something in the meantime. Nothing was taken back; check the new amount and try again.");
}
