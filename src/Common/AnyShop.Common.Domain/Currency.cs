namespace AnyShop.Common.Domain;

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
