namespace AnyShop.Common.Domain;

public static class Quantity
{
    public const decimal Max = 1_000_000m;

    /// <summary>Every quantity is a whole number of pieces until sale by weight exists (rule 2.4).</summary>
    public static void Check(InputChecks checks, decimal? quantity, string field)
    {
        checks.That(quantity is not null, field, "Quantity is required.");
        checks.That(quantity is null or > 0, field, "Quantity must be more than zero.");
        checks.That(quantity is null or <= Max, field, "Quantity is too large.");
        checks.That(quantity is null || quantity.Value.Scale == 0, field, "Quantity must be a whole number, without dots or commas.");
    }
}
