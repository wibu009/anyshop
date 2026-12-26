using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Catalog.Domain.ProductTypes;

/// <summary>What the configuration says about a product type. Always valid.</summary>
/// <param name="IsIngredient">Only used to make other things (rule 2.15). Nobody sells it.</param>
/// <param name="WarrantyMonths">How long the shop repairs a piece for free (rule 7.11). 0 for no warranty.</param>
/// <param name="Unit">What the quantities and the prices are about, for example a kilogram.</param>
/// <param name="TaxRate">A percentage. A setting of the shop says whether prices contain it (rule 1.4).</param>
public sealed record ProductTypeDefinition(
    string Name, TrackingMode TrackingMode, decimal TaxRate, IReadOnlyList<AttributeDefinition> Attributes,
    IReadOnlyList<OptionDefinition> Options, IReadOnlyList<ExtraGroup> Extras, bool IsIngredient = false, UnitOfMeasure Unit = UnitOfMeasure.Piece,
    int WarrantyMonths = 0)
{
    private const int MaxAttributes = 50;
    private const int MaxOptions = 3;
    private const int MaxChoices = 100;
    private const int MaxExtraGroups = 10;
    private const int MaxExtras = 50;
    private const int MaxKeyLength = 50;

    public static Result<ProductTypeDefinition> Create(
        string? name, TrackingMode? trackingMode, decimal? taxRate, IReadOnlyList<NewAttribute>? attributes, IReadOnlyList<NewOption>? options,
        IReadOnlyList<NewExtraGroup>? extras, bool isIngredient, UnitOfMeasure? unit, Currency currency, int? warrantyMonths = null)
    {
        var checks = new InputChecks();
        var typeName = checks.Text(name, "name", "Name", 100);
        Percentage.Check(checks, taxRate ?? 0, "taxRate", "The tax rate");

        checks.That(attributes is not null, "attributes", "The attributes are missing. Use an empty list for a type without attributes.");
        var newAttributes = checks.Items(attributes, "attributes");
        checks.That(newAttributes.Count <= MaxAttributes, "attributes", $"A product type can have at most {MaxAttributes} attributes.");
        var attributeDefinitions = new List<AttributeDefinition>();
        foreach (var (index, input) in newAttributes.Take(MaxAttributes).Index())
        {
            attributeDefinitions.Add(DefineAttribute(checks, $"attributes.{index}", input, attributeDefinitions));
        }

        var newOptions = checks.Items(options, "options");
        checks.That(newOptions.Count <= MaxOptions, "options", $"A product type can have at most {MaxOptions} options.");
        var optionDefinitions = new List<OptionDefinition>();
        foreach (var (index, input) in newOptions.Take(MaxOptions).Index())
        {
            optionDefinitions.Add(DefineOption(checks, $"options.{index}", input, optionDefinitions));
        }

        var newExtras = checks.Items(extras, "extras");
        checks.That(newExtras.Count <= MaxExtraGroups, "extras", $"A product type can have at most {MaxExtraGroups} groups of extras.");
        var extraGroups = new List<ExtraGroup>();
        foreach (var (index, input) in newExtras.Take(MaxExtraGroups).Index())
        {
            extraGroups.Add(DefineExtras(checks, $"extras.{index}", input, extraGroups, currency));
        }

        checks.That(!isIngredient || (trackingMode ?? TrackingMode.Quantity) is TrackingMode.Quantity or TrackingMode.Batch, "isIngredient", "Ingredients are counted by quantity, such as grams or milliliters.");
        checks.That(!isIngredient || newExtras.Count == 0, "extras", "Nobody sells an ingredient, so it has no extras.");

        checks.That(trackingMode != TrackingMode.Bundle || newExtras.Count == 0, "extras", "A bundle has parts and no extras.");

        checks.That(warrantyMonths is null or (>= 0 and <= 240), "warrantyMonths", "A warranty has 0 to 240 months.");
        checks.That(unit is null || Enum.IsDefined(unit.Value), "unit", $"Choose what it is sold by: {string.Join(", ", Enum.GetNames<UnitOfMeasure>())}.");
        checks.That((unit ?? UnitOfMeasure.Piece) == UnitOfMeasure.Piece || (trackingMode ?? TrackingMode.Quantity) is TrackingMode.Quantity or TrackingMode.Batch, "unit", "Only goods that are counted by quantity can be sold by weight, length or volume.");
        checks.That((unit ?? UnitOfMeasure.Piece) == UnitOfMeasure.Piece || newExtras.Count == 0, "extras", "Extras belong to one piece, so goods that are sold by weight, length or volume have none.");

        return checks.Error is { } error
            ? error
            : new ProductTypeDefinition(
                typeName, trackingMode ?? TrackingMode.Quantity, taxRate ?? 0, attributeDefinitions, optionDefinitions, extraGroups, isIngredient, unit ?? UnitOfMeasure.Piece, warrantyMonths ?? 0);
    }

    private static AttributeDefinition DefineAttribute(
        InputChecks checks, string field, NewAttribute input, IReadOnlyCollection<AttributeDefinition> earlier)
    {
        var (key, name) = Identify(checks, field, "attribute", input.Key, input.Name, [.. earlier.Select(a => (a.Key, a.Name))]);
        checks.That(input.Kind is { } kind && Enum.IsDefined(kind), field,
            $"Choose what kind of value the attribute \"{name}\" holds: {string.Join(", ", Enum.GetNames<AttributeKind>())}.");
        var choices = input.Kind == AttributeKind.Choice ? Values(checks, field, input.Choices) : [];
        checks.That(input.Kind == AttributeKind.Choice || input.Choices is null or { Count: 0 }, field,
            $"Only an attribute of the kind Choice has choices, not \"{name}\".");
        checks.That(input.Kind != AttributeKind.Choice || choices.Count > 0, field, $"Add at least one choice for \"{name}\".");
        return new AttributeDefinition(key, name, input.Kind ?? default, input.Required, choices);
    }

    private static OptionDefinition DefineOption(
        InputChecks checks, string field, NewOption input, IReadOnlyCollection<OptionDefinition> earlier)
    {
        var (key, name) = Identify(checks, field, "option", input.Key, input.Name, [.. earlier.Select(o => (o.Key, o.Name))]);
        return new OptionDefinition(key, name, Values(checks, field, input.Values));
    }

    private static ExtraGroup DefineExtras(
        InputChecks checks, string field, NewExtraGroup input, IReadOnlyCollection<ExtraGroup> earlier, Currency currency)
    {
        var (key, name) = Identify(checks, field, "group", input.Key, input.Name, [.. earlier.Select(g => (g.Key, g.Name))]);
        var items = new List<Extra>();
        var newItems = checks.Items(input.Items, field);
        checks.That(newItems.Count is > 0 and <= MaxExtras, field, $"The group \"{name}\" needs 1 to {MaxExtras} things to choose from.");
        foreach (var item in newItems.Take(MaxExtras))
        {
            var (itemKey, itemName) = Identify(checks, field, "extra", item.Key, item.Name, [.. items.Select(i => (i.Key, i.Name))]);
            currency.CheckUnitAmount(checks, item.Price ?? 0, field, $"The price of \"{itemName}\"");
            items.Add(new Extra(itemKey, itemName, item.Price ?? 0));
        }

        var most = input.Most ?? 1;
        checks.That(most is >= 1 and <= MaxExtras, field, $"One piece can have 1 to {MaxExtras} things of \"{name}\".");
        return new ExtraGroup(key, name, input.Required, most, items);
    }

    private static (string Key, string Name) Identify(
        InputChecks checks, string field, string what, string? inputKey, string? inputName, IReadOnlyCollection<(string Key, string Name)> earlier)
    {
        var name = checks.Text(inputName, field, $"The name of the {what}", 100);
        var key = inputKey ?? "";
        checks.That(key.Length is > 0 and <= MaxKeyLength && key.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '-'), field,
            $"The {what} \"{name}\" needs a key of small letters a-z, digits and hyphens, with at most {MaxKeyLength} characters.");
        checks.That(earlier.All(e => e.Key != key), field, $"The {what} key \"{key}\" appears twice.");
        checks.That(!earlier.Any(e => string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase)), field, $"The {what} \"{name}\" appears twice.");
        return (key, name);
    }

    private static List<string> Values(InputChecks checks, string field, IReadOnlyList<string>? inputs)
    {
        var values = (inputs ?? []).Select(v => v?.Trim() ?? "").Where(v => v.Length > 0).Distinct().ToList();
        checks.That(values.Count <= MaxChoices && values.All(v => v.Length <= 100), field,
            $"There can be at most {MaxChoices} values of 100 characters each.");
        return values;
    }
}
