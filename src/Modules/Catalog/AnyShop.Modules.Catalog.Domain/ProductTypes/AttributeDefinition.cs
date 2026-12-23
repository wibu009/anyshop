namespace AnyShop.Modules.Catalog.Domain.ProductTypes;

/// <param name="Key">Stays the same if the name changes, so stored values keep their meaning.</param>
public sealed record AttributeDefinition(
    string Key, string Name, AttributeKind Kind, bool Required, IReadOnlyList<string> Choices);
