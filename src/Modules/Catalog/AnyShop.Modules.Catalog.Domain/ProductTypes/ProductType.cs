using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Catalog.Domain.ProductTypes;

public sealed class ProductType
{
    private const int MaxAttributes = 50;
    private const int MaxChoices = 100;

    private ProductType()
    {
    }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = null!;
    public TrackingMode TrackingMode { get; private set; }
    public IReadOnlyList<AttributeDefinition> Attributes { get; private set; } = [];

    public static Result<ProductType> Create(string? name, IReadOnlyList<NewAttribute>? attributes)
    {
        var checks = new InputChecks();
        var typeName = checks.Text(name, "name", "Name", 100);
        var inputs = checks.Items(attributes, "attributes");
        checks.That(inputs.Count <= MaxAttributes, "attributes", $"A product type can have at most {MaxAttributes} attributes.");

        var definitions = new List<AttributeDefinition>();
        foreach (var (index, input) in inputs.Take(MaxAttributes).Index())
        {
            definitions.Add(Define(checks, index, input, definitions));
        }

        return checks.Error is { } error
            ? error
            : new ProductType
            {
                Id = Guid.CreateVersion7(), Name = typeName, TrackingMode = TrackingMode.Quantity, Attributes = definitions,
            };
    }

    private static AttributeDefinition Define(
        InputChecks checks, int index, NewAttribute input, IEnumerable<AttributeDefinition> earlier)
    {
        var field = $"attributes.{index}";
        var name = checks.Text(input.Name, field, "Attribute name", 100);
        checks.That(!earlier.Any(a => string.Equals(a.Name, name, StringComparison.OrdinalIgnoreCase)),
            field, $"The attribute \"{name}\" appears twice.");
        checks.That(input.Kind is { } kind && Enum.IsDefined(kind), field, "Choose what kind of value the attribute holds.");

        var choices = input.Kind == AttributeKind.Choice
            ? (input.Choices ?? []).Select(c => c?.Trim() ?? "").Where(c => c.Length > 0).Distinct().ToList()
            : [];
        checks.That(input.Kind != AttributeKind.Choice || choices.Count > 0, field, $"Add at least one choice for \"{name}\".");
        checks.That(choices.Count <= MaxChoices && choices.All(c => c.Length <= 100), field,
            $"An attribute can have at most {MaxChoices} choices of 100 characters each.");
        return new AttributeDefinition($"a{index + 1}", name, input.Kind ?? default, input.Required, choices);
    }
}
