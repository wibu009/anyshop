using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Orders.Domain.Pricing;

public static class PricingErrors
{
    public static readonly Error TooLarge = Error.InvalidField("lines", "The total of this sale is too large.");

    public static readonly Error ReasonRequired = Error.InvalidField("discountReason", "Say why there is a discount.");

    public static Error TooManyPoints(decimal left) =>
        Error.InvalidField("points", $"Points can only pay {DecimalText.Format(left)} here. Use fewer.");

    public static Error DiscountTooLarge(string field, decimal price) =>
        Error.InvalidField(field, $"The discount cannot be more than the price, {DecimalText.Format(price)}.");

    public static Error DiscountOverLimit(decimal maxPercent) => Error.InvalidField(
        "discount", $"All discounts together can take at most {DecimalText.Format(maxPercent)}% off this sale. Someone with a higher limit has to do it.");
}
