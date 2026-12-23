using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Payments.Domain;

public static class PaymentErrors
{
    public static readonly Error RefundTooLarge = Error.Conflict(
        "refund_too_large", "This refund is more than the money that is left from the order's payments.");
}
