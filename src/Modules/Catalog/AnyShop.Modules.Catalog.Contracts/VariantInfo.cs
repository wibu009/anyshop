namespace AnyShop.Modules.Catalog.Contracts;

public sealed record VariantInfo(Guid Id, string ProductName, string Sku, decimal Price, decimal AverageCost);
