namespace AnyShop.Modules.Catalog.Domain.ProductTypes;

/// <summary>An option as the author of a draft wrote it, before it is checked.</summary>
public sealed record NewOption(string? Key, string? Name, IReadOnlyList<string>? Values);
