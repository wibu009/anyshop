namespace AnyShop.Modules.Catalog.Domain.ProductTypes;

/// <summary>An attribute as the author of a draft wrote it, before it is checked.</summary>
public sealed record NewAttribute(string? Key, string? Name, AttributeKind? Kind, bool Required, IReadOnlyList<string>? Choices);
