using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Orders.Domain.Orders;

public static class OrderErrors
{
    public static readonly Error NotFound = Error.NotFound("This order does not exist.");

    public static readonly Error LineNotFound = Error.NotFound("This order has no such product line.");

    public static Error AlreadyReturned(string productName) =>
        Error.Conflict("already_returned", $"\"{productName}\" was already returned.");

    public static Error TotalChanged(decimal total, decimal expected, string currency) =>
        Error.Conflict("total_changed",
            $"The total is now {DecimalText.Format(total)} {currency}, not {DecimalText.Format(expected)}. "
            + "A price has changed. Nothing was sold; check the new total and try again.");
}
