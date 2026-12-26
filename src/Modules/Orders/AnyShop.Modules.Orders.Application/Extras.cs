using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Orders.Domain.Pricing;

namespace AnyShop.Modules.Orders.Application;

/// <summary>What a customer chose for a line, the same at the counter, at a till without a connection and in the web shop.</summary>
/// <param name="Ids">For example <c>topping/pearls</c>.</param>
internal sealed record Extras(IReadOnlyList<string>? Ids, string? Note)
{
    private const int Max = 50;
    private const int MaxNote = 200;

    /// <summary>In a fixed order and without anything empty, so the same choice is always equal.</summary>
    public Extras Clean() => new(Ids is { Count: > 0 } ? [.. Ids.Order(StringComparer.Ordinal)] : null, string.IsNullOrWhiteSpace(Note) ? null : Note.Trim());

    /// <summary>Tells lines of the same product apart.</summary>
    public string Key => $"{string.Join('|', Clean().Ids ?? [])}\n{Clean().Note}";

    public void Validate(InputChecks checks, string field)
    {
        checks.OptionalText(Note, $"{field}.note", "The note", MaxNote);
        checks.That(Ids is null || (Ids.Count <= Max && Ids.All(i => i is { Length: > 0 and <= 101 }) && Ids.Distinct().Count() == Ids.Count), $"{field}.extras", "This is not a choice of extras.");
    }

    /// <summary>Adds the ingredients and what they cost now, and what it is sold by.</summary>
    /// <param name="parts">What a guest got already, if the bundle has something else in it by now.</param>
    public static PricedItem MadeOf(PricedItem item, VariantInfo variant, IEnumerable<string> extraIds, IReadOnlyList<LineIngredient>? parts = null)
    {
        var used = parts is { Count: > 0 } ? parts : variant.UsedFor(extraIds).GroupBy(i => i.VariantId).Select(g => new LineIngredient(g.Key, g.Sum(i => i.Amount), g.First().UnitCost, variant.IsBundle ? g.First().Name : null)).ToList();
        return item with { UnitCost = item.UnitCost + UnitCost.Round(used.Sum(i => i.Amount * i.UnitCost)), Ingredients = used, Unit = variant.Unit, WarrantyMonths = variant.WarrantyMonths };
    }

    /// <summary>Adds names and prices. What does not fit is left out, so a cart can still show its prices.</summary>
    /// <returns>Also what does not fit. Then nobody may sell it like this.</returns>
    public (PricedItem Item, Error? Problem) AddTo(PricedItem item, VariantInfo variant)
    {
        var ids = Ids ?? [];
        var chosen = variant.Extras.SelectMany(g => g.Items.Select(i => new LineExtra($"{g.Key}/{i.Key}", g.Name, i.Name, i.Price))).Where(e => ids.Contains(e.Id)).ToList();
        var problem = variant.CheckQuantity(item.Quantity) ?? (chosen.Count < ids.Count ? ExtraErrors.Changed(variant.Label) : variant is { IsBundle: true, Recipe.Count: 0 } ? ExtraErrors.NoParts(variant.Label) : null);
        foreach (var group in variant.Extras)
        {
            var count = chosen.Count(e => e.Id.StartsWith($"{group.Key}/", StringComparison.Ordinal));
            problem ??= group.Required && count == 0 ? ExtraErrors.Missing(variant.Label, group.Name)
                : count > group.Most ? ExtraErrors.TooMany(variant.Label, group.Name, group.Most) : null;
        }

        var texts = chosen.GroupBy(e => e.Group).Select(g => $"{g.Key}: {string.Join(" + ", g.Select(e => e.Name))}").Prepend(item.Options).Where(t => t.Length > 0);
        return (MadeOf(item, variant, chosen.Select(e => e.Id)) with { Options = string.Join(", ", texts), UnitPrice = item.UnitPrice + chosen.Sum(e => e.Price),
            Extras = chosen, Note = Clean().Note }, problem);
    }
}

internal static class ExtraErrors
{
    public static Error Changed(string product) =>
        Error.Conflict("extras_changed", $"What a customer can choose for \"{product}\" has changed. Choose again.");

    public static Error NoParts(string product) =>
        Error.Conflict("bundle_empty", $"Nobody has said yet what is in \"{product}\". Its page has a place for it.");

    public static Error Missing(string product, string group) =>
        Error.Conflict("extras_missing", $"Choose \"{group}\" for \"{product}\".");

    public static Error TooMany(string product, string group, int most) =>
        Error.Conflict("extras_too_many", $"\"{product}\" can have at most {most} of \"{group}\".");
}
