using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Catalog.Domain.Products;
using AnyShop.Modules.Storefront.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Catalog.Application.Shop.GetShopProducts;

internal sealed class GetShopProductsQueryHandler(IReadDb db, IWebShop shop, IAvailability availability) : IQueryHandler<GetShopProductsQuery, ShopProductsResponse>
{
    private const int MaxSize = 48;
    private const int MaxFilters = 30;

    public async Task<Result<ShopProductsResponse>> HandleAsync(GetShopProductsQuery query, CancellationToken ct)
    {
        if (!await shop.IsVisibleAsync(ct))
        {
            return ShopErrors.Closed;
        }

        // PostgreSQL cannot compare with a NUL character, and nothing contains one.
        if (query.Kind?.Contains('\0') == true || query.Filters.Any(f => f.Contains('\0')))
        {
            return new ShopProductsResponse(0, []);
        }

        var products = db.Query<Product>().Where(p => p.IsOnline && p.Variants.Any(v => !v.IsArchived));
        if (!string.IsNullOrWhiteSpace(query.Kind))
        {
            products = products.Where(p => p.Type.Key == query.Kind);
        }

        foreach (var word in ProductSearch.Plain(query.Search?[..Math.Min(query.Search.Length, 100)] ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(8))
        {
            products = products.Where(p => p.SearchText.Contains(word));
        }

        foreach (var values in query.Filters.Take(MaxFilters).GroupBy(f => f[..Math.Max(0, f.IndexOf('='))]).Select(g => g.ToList()))
        {
            products = products.Where(p => p.Facets.Any(f => values.Contains(f)));
        }

        var inStock = (await availability.GetAsync(variantIds: null, ct)).Keys.ToList();
        if (query.InStockOnly)
        {
            products = products.Where(p => p.Variants.Any(v => !v.IsArchived && inStock.Contains(v.Id)));
        }

        var total = await products.CountAsync(ct);
        var sorted = query.Sort switch
        {
            ShopSort.Cheapest => products.OrderBy(p => p.Variants.Where(v => !v.IsArchived).Min(v => v.Price)).ThenBy(p => p.Id),
            ShopSort.Dearest => products.OrderByDescending(p => p.Variants.Where(v => !v.IsArchived).Max(v => v.Price)).ThenBy(p => p.Id),
            ShopSort.Name => products.OrderBy(p => p.SearchText).ThenBy(p => p.Id),
            _ => products.OrderByDescending(p => p.Id),
        };
        var size = Math.Clamp(query.Size, 1, MaxSize);
        var page = await sorted.Skip((Math.Clamp(query.Page, 1, 10_000) - 1) * size).Take(size)
            .Select(p => new
            {
                p.Slug, p.Name, Kind = p.Type.Name, p.ImageIds,
                Variants = p.Variants.Where(v => !v.IsArchived).Select(v => new { v.Id, v.Price }).ToList(),
            }).ToListAsync(ct);
        return new ShopProductsResponse(total, page.ConvertAll(p => new ShopProductSummary(p.Slug!, p.Name, p.Kind, p.Variants.Min(v => v.Price),
            p.Variants.Max(v => v.Price), p.Variants.Any(v => inStock.Contains(v.Id)), p.Variants.Count == 1 ? p.Variants[0].Id : null, p.ImageIds)));
    }
}
