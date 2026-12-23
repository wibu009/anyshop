namespace AnyShop.Common.Domain;

/// <summary>A share of something, such as a tax rate or a discount, with at most two decimal places.</summary>
public static class Percentage
{
    public static void Check(InputChecks checks, decimal? percentage, string field, string label) =>
        checks.That(percentage is >= 0 and <= 100 && percentage.Value.Scale <= 2, field,
            $"{label} must be from 0 to 100 with at most 2 decimal places.");
}
