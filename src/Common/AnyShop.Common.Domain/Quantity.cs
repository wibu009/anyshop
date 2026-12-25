namespace AnyShop.Common.Domain;

public static class Quantity
{
    public const decimal Max = 1_000_000m;

    /// <summary>A gram of what is sold by the kilogram.</summary>
    public const int Decimals = 3;

    /// <summary>What every quantity has to be. Whether it can be divided depends on the product (rule 2.4).</summary>
    public static void Check(InputChecks checks, decimal? quantity, string field)
    {
        checks.That(quantity is not null, field, "Quantity is required.");
        checks.That(quantity is null or > 0, field, "Quantity must be more than zero.");
        checks.That(quantity is null or <= Max, field, "Quantity is too large.");
        checks.That(quantity is null || IsFine(quantity.Value), field, $"A quantity can have at most {Decimals} decimals.");
    }

    /// <summary>What people send about pieces. In half of the world 1.000 is a thousand, so nobody may read it as one.</summary>
    public static bool IsWhole(decimal typed) => typed.Scale == 0;

    public static bool IsFine(decimal quantity) => decimal.Round(quantity, Decimals) == quantity;
}
