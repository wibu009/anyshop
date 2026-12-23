using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Catalog.Domain.ProductTypes;

/// <summary>What the configuration says about a product type. Always valid.</summary>
/// <param name="TaxRate">A percentage. A setting of the shop says whether prices contain it (rule 1.4).</param>
public sealed record ProductTypeDefinition(
    string Name, TrackingMode TrackingMode, decimal TaxRate, IReadOnlyList<AttributeDefinition> Attributes,
    IReadOnlyList<OptionDefinition> Options)
{
    private const int MaxAttributes = 50;
    private const int MaxOptions = 3;
    private const int MaxChoices = 100;
    private const int MaxKeyLength = 50;

    public static Result<ProductTypeDefinition> Create(
        string? name, TrackingMode? trackingMode, decimal? taxRate, IReadOnlyList<NewAttribute>? attributes, IReadOnlyList<NewOption>? options)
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

        return checks.Error is { } error
            ? error
            : new ProductTypeDefinition(
                typeName, trackingMode ?? TrackingMode.Quantity, taxRate ?? 0, attributeDefinitions, optionDefinitions);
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
