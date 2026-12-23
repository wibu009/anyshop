using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Catalog.Application.Shop.GetShopProducts;

/// <param name="Search">Every word must be found somewhere.</param>
/// <param name="Kind">The key of a product type.</param>
/// <param name="Filters">Such as <c>o:size=M</c>. Several values of one filter mean any of them.</param>
/// <param name="Page">Starts with 1.</param>
[Public]
public sealed record GetShopProductsQuery(string? Search, string? Kind, IReadOnlyList<string> Filters, ShopSort Sort, bool InStockOnly, int Page, int Size)
    : IQuery<ShopProductsResponse>;

public enum ShopSort
{
    Newest,
    Cheapest,
    Dearest,
    Name,
}

public sealed record ShopProductsResponse(int Total, IReadOnlyList<ShopProductSummary> Products);

/// <param name="PriceTo">Higher than the price if the variants cost different amounts.</param>
/// <param name="VariantId">Only if there is nothing to choose, so the product can go into the cart at once.</param>
public sealed record ShopProductSummary(
    string Slug, string Name, string Kind, decimal Price, decimal PriceTo, bool IsInStock, Guid? VariantId, IReadOnlyList<Guid> ImageIds);
