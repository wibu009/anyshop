using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Orders.Domain.Rules;

public static class RuleErrors
{
    public const string ConfirmationCode = "rule_confirmation";

    public static Error Refused(ShopRule rule) => Error.Conflict("rule_refused", rule.Then.Text ?? rule.Name);

    public static Error NotConfirmed(ShopRule rule) => Error.Conflict(ConfirmationCode, $"Confirm first: {rule.Then.Text ?? rule.Name}");
}
