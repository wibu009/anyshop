using AnyShop.Common.Application.Access;
using AnyShop.Modules.Catalog.Domain.Products;
using System.Text.Json.Nodes;

namespace AnyShop.Modules.Catalog.Application.Products;

public sealed record ProductResponse(
    Guid Id, Guid ProductTypeId, string Name, JsonObject Attributes, IReadOnlyList<VariantResponse> Variants)
{
    internal static ProductResponse From(Product product, Access access) =>
        new(product.Id, product.ProductTypeId, product.Name, product.Attributes, [.. product.Variants.Select(v => VariantResponse.From(v, access))]);
}
