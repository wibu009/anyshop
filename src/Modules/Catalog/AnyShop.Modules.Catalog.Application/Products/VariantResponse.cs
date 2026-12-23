using AnyShop.Modules.Catalog.Domain.Products;

namespace AnyShop.Modules.Catalog.Application.Products;

public sealed record VariantResponse(Guid Id, string Sku, decimal Price, decimal AverageCost)
{
    internal static VariantResponse From(Variant variant) => new(variant.Id, variant.Sku, variant.Price, variant.AverageCost);
}
