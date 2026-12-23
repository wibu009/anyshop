using System.Text.Json.Nodes;
using AnyShop.Modules.Catalog.Domain.Products;

namespace AnyShop.Modules.Catalog.Application.Products;

public sealed record ProductResponse(
    Guid Id, Guid ProductTypeId, string Name, JsonObject Attributes, IReadOnlyList<VariantResponse> Variants)
{
    internal static ProductResponse From(Product product) =>
        new(product.Id, product.ProductTypeId, product.Name, product.Attributes, [.. product.Variants.Select(VariantResponse.From)]);
}
