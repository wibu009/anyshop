using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Payments.Domain;

public static class PaymentErrors
{
    public static readonly Error RefundTooLarge = Error.Conflict(
        "refund_too_large", "This refund is more than the money that is left from the order's payments.");

    public static Error RefundOverRole(decimal limit) => Error.Conflict("refund_over_limit",
        $"You can pay back at most {DecimalText.Format(limit)} for one return. Someone with a higher limit has to do it.");

    public static Error RefundOverDailyLimit(decimal left) => Error.Conflict("daily_refund_limit",
        $"The shop has a limit for cash refunds in 24 hours, and only {DecimalText.Format(left)} of it is left. The owner can change it.");

    public static Error CashReceivedTooSmall(decimal due) => Error.InvalidField(
        "cashReceived", $"The customer has to pay {DecimalText.Format(due)}, but handed over less.");
}
