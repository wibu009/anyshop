using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Modules.Catalog.Contracts;

namespace AnyShop.Modules.Catalog.Application.Shop.GetShopProducts;

/// <param name="Search">Every word must be found somewhere.</param>
/// <param name="Kind">The key of a product type.</param>
/// <param name="Category">The address of a category. The ones inside of it count as well.</param>
/// <param name="Filters">Such as <c>o:size=M</c>. Several values of one filter mean any of them.</param>
/// <param name="OnSaleOnly">Only what an event makes cheaper now.</param>
/// <param name="Page">Starts with 1.</param>
/// <param name="VariantIds">Only the products with these variants, in this order if they are not sorted otherwise.</param>
[Public]
public sealed record GetShopProductsQuery(string? Search, string? Kind, IReadOnlyList<string> Filters, ShopSort Sort, bool InStockOnly, bool OnSaleOnly, int Page, int Size,
    List<Guid>? VariantIds = null, string? Category = null, List<Guid>? ProductIds = null)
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
/// <param name="RegularPrice">What the cheapest variant costs without the sale. Empty if it is not cheaper now.</param>
/// <param name="IsPreorder">Nothing is left, but customers can order it before the goods are there.</param>
/// <param name="VariantId">Only if there is nothing to choose, so the product can go into the cart at once.</param>
public sealed record ShopProductSummary(
    Guid Id, string Slug, string Name, string Kind, decimal Price, decimal PriceTo, decimal? RegularPrice, bool IsInStock, Guid? VariantId, IReadOnlyList<Guid> ImageIds, UnitOfMeasure Unit, bool IsPreorder, ProductRating? Rating);
