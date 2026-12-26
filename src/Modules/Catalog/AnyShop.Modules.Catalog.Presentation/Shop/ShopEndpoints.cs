using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Catalog.Application.Shop.GetKinds;
using AnyShop.Modules.Catalog.Application.Shop.GetShopCategories;
using AnyShop.Modules.Catalog.Application.Shop.GetShopProduct;
using AnyShop.Modules.Catalog.Application.Shop.GetShopProducts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Catalog.Presentation.Shop;

/// <summary>The products as visitors see them: no costs, no SKUs, no exact stock.</summary>
internal sealed class ShopEndpoints : IEndpoint
{
    public void Map(IEndpointRouteBuilder api)
    {
        var shop = api.MapGroup("/web-shop").AllowAnonymous().RequireRateLimiting(RateLimits.Read);
        shop.MapGet("/kinds", async (IQueryHandler<GetKindsQuery, IReadOnlyList<KindResponse>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetKindsQuery(), ct)).ToOk());
        shop.MapGet("/categories", async (IQueryHandler<GetShopCategoriesQuery, IReadOnlyList<ShopCategory>> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetShopCategoriesQuery(), ct)).ToOk());
        shop.MapGet("/products", async (
            string? search, string? kind, string? category, string[]? filter, ShopSort? sort, bool? inStock, bool? onSale, Guid[]? variant, Guid[]? product, int? page, int? size,
            IQueryHandler<GetShopProductsQuery, ShopProductsResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(
                new GetShopProductsQuery(search, kind, filter ?? [], sort ?? ShopSort.Newest, inStock ?? false, onSale ?? false, page ?? 1, size ?? 24, variant?.Take(50).ToList(), category, product?.Take(200).ToList()), ct)).ToOk());
        shop.MapGet("/products/{slug}", async (string slug, IQueryHandler<GetShopProductQuery, ShopProductResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetShopProductQuery(slug), ct)).ToOk());
    }
}
