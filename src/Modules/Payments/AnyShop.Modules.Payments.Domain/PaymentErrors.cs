using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Payments.Domain;

public static class PaymentErrors
{
    public static readonly Error PaidBackMore = Error.Conflict("paid_back_more", "More was paid back to customers than these payments bring. Choose more payments of the same payout.");

    public static readonly Error RefundTooLarge = Error.Conflict(
        "refund_too_large", "This refund is more than the money that is left from the order's payments.");

    public static readonly Error RefundRequestNotFound = Error.NotFound("This refund does not exist.");

    public static readonly Error RefundDecided = Error.Conflict("refund_decided", "Someone already decided about this refund.");

    public static readonly Error SecondPersonNeeded = Error.Forbidden(
        "You asked for this refund, so another person has to approve it.");

    public static Error DifferenceNeedsReason(decimal expected) => Error.InvalidField("note",
        $"The customers paid {DecimalText.Format(expected)}. Write why another amount arrived, for example the fee of the carrier.");

    public static readonly Error RefundWithoutDestination = Error.Conflict("no_destination",
        "The bank account of this refund was removed. Reject it, and ask for a new one.");

    public static readonly Error AlreadySettled = Error.Conflict(
        "already_settled", "One of these payments was already paid out by the carrier. Load the page again.");

    public static Error RefundOverOwed(decimal owed) => Error.Conflict("refund_too_large",
        $"The shop owes only {DecimalText.Format(owed)} for this order that nobody asked to refund yet.");

    /// <summary>Otherwise a stolen card could be turned into cash (rule 6.6).</summary>
    public static Error OriginalSource(decimal most) => Error.Conflict("original_source",
        $"This money came in through the payment gateway or a gift card, so it goes back there. Only {DecimalText.Format(most)} can be paid back in another way. "
        + "Take the goods back without paying out money, and then refund it on the page of the order.");

    public static readonly Error RefundChanged = Error.Conflict("refund_changed", "Somebody paid money of this order back in this moment. Look at it again and repeat it.");

    public static readonly Error OwnTransfer = Error.Conflict("own_transfer",
        "You recorded a bank transfer for these goods, so somebody else has to pay it back in cash. Or take the goods back without paying out money, and ask for a refund to the bank account of the customer.");

    public static Error RefundOverRole(decimal limit) => Error.Conflict("refund_over_limit",
        $"You can pay back at most {DecimalText.Format(limit)} for one order. Someone with a higher limit has to do it.");

    public static Error RefundOverDailyLimit(decimal left) => Error.Conflict("daily_refund_limit",
        $"The shop has a limit for all refunds in 24 hours, and only {DecimalText.Format(left)} of it is left. The owner can change it.");

    public static Error CashReceivedTooSmall(decimal due) => Error.InvalidField(
        "cashReceived", $"The customer has to pay {DecimalText.Format(due)}, but handed over less.");
}
