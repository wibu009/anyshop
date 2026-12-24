namespace AnyShop.Common.Domain;

/// <summary>The shop's only currency (rule 1.1).</summary>
public sealed record Currency(string Code, int Decimals)
{
    /// <summary>Keeps totals far away from the limits of <see cref="decimal"/> and the database columns.</summary>
    public const decimal MaxUnitAmount = 100_000_000_000m;

    /// <summary>The number of decimal places of each currency, from ISO 4217.</summary>
    private static readonly Dictionary<string, int> Known = List(
        (0, "BIF CLP DJF GNF ISK JPY KMF KRW PYG RWF UGX VND VUV XAF XOF XPF"),
        (2, "AED ALL AMD ARS AUD AZN BAM BBD BDT BND BOB BRL BSD BWP BYN BZD CAD CHF CNY COP CRC CZK DKK DOP DZD EGP ETB EUR FJD "
            + "GBP GEL GHS GTQ HKD HNL HUF IDR ILS INR JMD KES KGS KHR KZT LAK LKR MAD MDL MKD MMK MNT MOP MUR MVR MXN MYR MZN NAD NGN "
            + "NIO NOK NPR NZD PAB PEN PGK PHP PKR PLN QAR RON RSD SAR SEK SGD THB TJS TRY TTD TWD TZS UAH USD UYU UZS ZAR ZMW"),
        (3, "BHD IQD JOD KWD LYD OMR TND"));

    public static Currency FromCode(string? code) =>
        code is not null && Known.TryGetValue(code, out var decimals)
            ? new Currency(code, decimals)
            : throw new InvalidOperationException(
                $"Shop:Currency must be one of {string.Join(", ", Known.Keys.Order(StringComparer.Ordinal))}, but it is '{code}'.");

    private static Dictionary<string, int> List(params (int Decimals, string Codes)[] groups) =>
        groups.SelectMany(g => g.Codes.Split(' ').Select(code => (code, g.Decimals))).ToDictionary(c => c.code, c => c.Decimals);

    /// <summary>Such as 0.01 USD.</summary>
    public decimal SmallestUnit => new(1, 0, 0, false, (byte)Decimals);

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
