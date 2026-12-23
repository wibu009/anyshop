namespace AnyShop.Modules.Catalog.Domain.ProductTypes;

/// <param name="Key">Stays the same if the name changes, so stored values keep their meaning.</param>
/// <param name="IsArchived">No longer offered for new products. Existing products keep their value (rule 2.5).</param>
public sealed record AttributeDefinition(
    string Key, string Name, AttributeKind Kind, bool Required, IReadOnlyList<string> Choices, bool IsArchived = false);
