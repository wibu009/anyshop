using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Catalog.Domain.ProductTypes;

/// <summary>What the configuration says about a product type. Always valid.</summary>
public sealed record ProductTypeDefinition(string Name, TrackingMode TrackingMode, IReadOnlyList<AttributeDefinition> Attributes)
{
    private const int MaxAttributes = 50;
    private const int MaxChoices = 100;
    private const int MaxKeyLength = 50;

    public static Result<ProductTypeDefinition> Create(string? name, TrackingMode? trackingMode, IReadOnlyList<NewAttribute>? attributes)
    {
        var checks = new InputChecks();
        var typeName = checks.Text(name, "name", "Name", 100);
        checks.That(attributes is not null, "attributes", "The attributes are missing. Use an empty list for a type without attributes.");
        var inputs = checks.Items(attributes, "attributes");
        checks.That(inputs.Count <= MaxAttributes, "attributes", $"A product type can have at most {MaxAttributes} attributes.");

        var definitions = new List<AttributeDefinition>();
        foreach (var (index, input) in inputs.Take(MaxAttributes).Index())
        {
            definitions.Add(Define(checks, index, input, definitions));
        }

        return checks.Error is { } error
            ? error
            : new ProductTypeDefinition(typeName, trackingMode ?? TrackingMode.Quantity, definitions);
    }

    private static AttributeDefinition Define(
        InputChecks checks, int index, NewAttribute input, IReadOnlyCollection<AttributeDefinition> earlier)
    {
        var field = $"attributes.{index}";
        var name = checks.Text(input.Name, field, "Attribute name", 100);
        var key = input.Key ?? "";
        checks.That(key.Length is > 0 and <= MaxKeyLength && key.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '-'), field,
            $"The attribute \"{name}\" needs a key of small letters a-z, digits and hyphens, with at most {MaxKeyLength} characters.");
        checks.That(earlier.All(a => a.Key != key), field, $"The attribute key \"{key}\" appears twice.");
        checks.That(!earlier.Any(a => string.Equals(a.Name, name, StringComparison.OrdinalIgnoreCase)),
            field, $"The attribute \"{name}\" appears twice.");
        checks.That(input.Kind is { } kind && Enum.IsDefined(kind), field,
            $"Choose what kind of value the attribute \"{name}\" holds: {string.Join(", ", Enum.GetNames<AttributeKind>())}.");

        var choices = input.Kind == AttributeKind.Choice
            ? (input.Choices ?? []).Select(c => c?.Trim() ?? "").Where(c => c.Length > 0).Distinct().ToList()
            : [];
        checks.That(input.Kind == AttributeKind.Choice || input.Choices is null or { Count: 0 }, field, $"Only an attribute of the kind Choice has choices, not \"{name}\".");
        checks.That(input.Kind != AttributeKind.Choice || choices.Count > 0, field, $"Add at least one choice for \"{name}\".");
        checks.That(choices.Count <= MaxChoices && choices.All(c => c.Length <= 100), field,
            $"An attribute can have at most {MaxChoices} choices of 100 characters each.");
        return new AttributeDefinition(key, name, input.Kind ?? default, input.Required, choices);
    }
}
