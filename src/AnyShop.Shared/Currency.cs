using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AnyShop.Shared;

/// <summary>A unit cost can be an average, so it is finer than an amount of money (rule 4.2).</summary>
public static class UnitCost
{
    private const int Decimals = 6;

    public static decimal Round(decimal cost) => Math.Round(cost, Decimals, MidpointRounding.AwayFromZero);

    public static PropertyBuilder<decimal> HasUnitCostPrecision(this PropertyBuilder<decimal> property) =>
        property.HasPrecision(28, Decimals);
}

/// <summary>The shop's only currency (rule 1.1).</summary>
public sealed record Currency(string Code, int Decimals)
{
    /// <summary>Keeps totals far away from the limits of <see cref="decimal"/> and the database columns.</summary>
    public const decimal MaxUnitAmount = 100_000_000_000m;

    private static readonly Dictionary<string, int> Known = new()
    {
        ["VND"] = 0, ["JPY"] = 0, ["USD"] = 2, ["EUR"] = 2, ["GBP"] = 2,
    };

    public static Currency FromCode(string? code) =>
        code is not null && Known.TryGetValue(code, out var decimals)
            ? new Currency(code, decimals)
            : throw new InvalidOperationException(
                $"Shop:Currency must be one of {string.Join(", ", Known.Keys)}, but it is '{code}'.");

    /// <summary>Rounds an amount to the smallest unit; halves round away from zero (rule 1.2).</summary>
    public decimal Round(decimal amount) => Math.Round(amount, Decimals, MidpointRounding.AwayFromZero);

    public void CheckUnitAmount(InputChecks checks, decimal? amount, string field, string label)
    {
        checks.That(amount is not null, field, $"{label} is required.");
        checks.That(amount is null or >= 0, field, $"{label} cannot be negative.");
        checks.That(amount is null or <= MaxUnitAmount, field, $"{label} is too large.");
        // Looks at the digits as typed: "80.000" is how some people write 80,000, so it must not become 80.
        checks.That(amount is null || amount.Value.Scale <= Decimals, field, Decimals == 0
            ? $"{label} must be a whole number of {Code}, without dots or commas."
            : $"{label} can have at most {Decimals} decimal places.");
    }
}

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
