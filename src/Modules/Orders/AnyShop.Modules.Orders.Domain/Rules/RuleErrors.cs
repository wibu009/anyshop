using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Orders.Domain.Rules;

public static class RuleErrors
{
    public const string ConfirmationCode = "rule_confirmation";

    public static readonly Error CouponUnknown = Error.Conflict("coupon_unknown", "There is no such code. Check how it is written.");

    public static readonly Error CouponNotNow = Error.Conflict("coupon_not_now", "This code does not count here or at this time.");

    public static readonly Error CouponUsedUp = Error.Conflict("coupon_used_up", "This code was used as often as it can be.");

    public static readonly Error CouponUsedByCustomer = Error.Conflict("coupon_used_by_customer", "This phone number has used this code as often as it can.");

    public static readonly Error CouponNeedsCustomer = Error.Conflict("coupon_needs_customer", "Choose the customer first. Everybody can use this code only a few times.");

    public static readonly Error TooManyCodes = Error.Conflict("too_many_codes", "You tried many codes. Try again in ten minutes.");

    /// <summary>The goods do not fit, or the customer gets more without the code.</summary>
    public static Error CouponDoesNothing(ShopRule rule) =>
        Error.Conflict("coupon_does_nothing", $"The code for \"{rule.Name}\" does not fit to these products, or another offer is better.");

    public static Error Refused(ShopRule rule) => Error.Conflict("rule_refused", rule.Then.Text ?? rule.Name);

    public static Error NotConfirmed(ShopRule rule) => Error.Conflict(ConfirmationCode, $"Confirm first: {rule.Then.Text ?? rule.Name}");
}
