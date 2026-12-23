using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Payments.Domain;

public static class PaymentErrors
{
    public static readonly Error RefundTooLarge = Error.Conflict(
        "refund_too_large", "This refund is more than the money that is left from the order's payments.");

    public static Error CashReceivedTooSmall(decimal due) => Error.InvalidField(
        "cashReceived", $"The customer has to pay {DecimalText.Format(due)}, but handed over less.");
}
