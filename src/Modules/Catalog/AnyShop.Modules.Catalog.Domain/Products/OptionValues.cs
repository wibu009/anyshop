using System.Collections.ObjectModel;
using AnyShop.Common.Domain;
using AnyShop.Modules.Catalog.Domain.ProductTypes;

namespace AnyShop.Modules.Catalog.Domain.Products;

/// <summary>Combines option values into variants and gives each a readable SKU.</summary>
internal static class OptionValues
{
    public const int MaxVariants = 200;
    private const int MaxValueLength = 50;

    /// <summary>
    /// Every combination of the given values, for example S/Red, S/Blue, M/Red and M/Blue. Without values there is
    /// one combination that is empty.
    /// </summary>
    public static IReadOnlyList<IReadOnlyDictionary<string, string>> Combine(
        IReadOnlyList<OptionDefinition> options, IReadOnlyDictionary<string, List<string>>? input, InputChecks checks)
    {
        input ??= ReadOnlyDictionary<string, List<string>>.Empty;
        foreach (var unknown in input.Keys.Where(key => options.All(o => o.Key != key)))
        {
            checks.Fail($"options.{unknown}", "This product type has no such option.");
        }

        IReadOnlyList<IReadOnlyDictionary<string, string>> combinations = [new Dictionary<string, string>()];
        foreach (var option in options)
        {
            var values = (input.GetValueOrDefault(option.Key) ?? []).Select(v => v?.Trim() ?? "").Where(v => v.Length > 0)
                .DistinctBy(v => v.ToUpperInvariant()).ToList();
            checks.That(values.All(v => v.Length <= MaxValueLength && !v.Contains('\0')), $"options.{option.Key}",
                $"A value of {option.Name} can have at most {MaxValueLength} characters.");
            if (values.Count == 0)
            {
                continue;
            }

            if (combinations.Count * values.Count > MaxVariants)
            {
                checks.Fail("options", $"These options make more than {MaxVariants} variants.");
                return [];
            }

            combinations = [.. combinations.SelectMany(c => values.Select(v => new Dictionary<string, string>(c) { [option.Key] = v }))];
        }

        return combinations;
    }

    /// <summary>The SKU of the product with a short form of every value, such as <c>TEE-M-RED</c>.</summary>
    /// <param name="taken">SKUs that are in use. Then the new one gets a number.</param>
    public static string Sku(string productSku, IReadOnlyDictionary<string, string> values, IReadOnlySet<string> taken)
    {
        var ending = string.Concat(values.Values.Select(Shorten).Where(part => part.Length > 0).Select(part => $"-{part}"));
        var candidate = Fit(productSku, ending);
        for (var n = 2; taken.Contains(candidate); n++)
        {
            candidate = Fit(productSku, $"{ending}-{n}");
        }

        return candidate;
    }

    /// <summary>Shortens the beginning if needed, because the ending is what tells variants apart.</summary>
    private static string Fit(string productSku, string ending) =>
        productSku[..Math.Min(productSku.Length, Variant.MaxSkuLength - ending.Length)] + ending;

    private static string Shorten(string value)
    {
        var code = PlainLetters.ToCode(value);
        return code[..Math.Min(code.Length, 12)];
    }
}
