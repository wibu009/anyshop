namespace AnyShop.Modules.Catalog.Domain.ProductTypes;

/// <summary>Something that makes variants of a product, such as size or color.</summary>
/// <param name="Values">Suggestions. A product may use other values.</param>
/// <param name="IsArchived">No longer offered for new variants. Existing variants keep their value.</param>
public sealed record OptionDefinition(string Key, string Name, IReadOnlyList<string> Values, bool IsArchived = false);
