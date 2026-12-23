namespace AnyShop.Modules.Catalog.Domain.ProductTypes;

/// <summary>An attribute as the owner typed it, before it is checked.</summary>
public sealed record NewAttribute(string? Name, AttributeKind? Kind, bool Required, IReadOnlyList<string>? Choices);
