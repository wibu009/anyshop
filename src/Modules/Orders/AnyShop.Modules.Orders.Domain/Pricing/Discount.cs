using AnyShop.Common.Domain;

namespace AnyShop.Modules.Orders.Domain.Pricing;

/// <summary>A reduction as a percentage or as an amount, never both.</summary>
public sealed record Discount(decimal? Percent, decimal? Amount)
{
    public static void Check(InputChecks checks, Discount? discount, string field, Currency currency)
    {
        if (discount is null)
        {
            return;
        }

        checks.That(discount.Percent is null != discount.Amount is null, field, "Give a discount as a percentage or as an amount.");
        if (discount.Percent is not null)
        {
            Percentage.Check(checks, discount.Percent, field, "The discount");
        }

        if (discount.Amount is not null)
        {
            currency.CheckUnitAmount(checks, discount.Amount, field, "The discount");
        }
    }

    internal decimal Of(decimal price, Currency currency) => Amount ?? currency.Round(price * Percent!.Value / 100);
}
