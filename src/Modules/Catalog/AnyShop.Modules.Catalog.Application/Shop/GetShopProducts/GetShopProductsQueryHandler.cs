using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Catalog.Domain.Categories;
using AnyShop.Modules.Catalog.Domain.Products;
using AnyShop.Modules.Storefront.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Catalog.Application.Shop.GetShopProducts;

internal sealed class GetShopProductsQueryHandler(IReadDb db, IWebShop shop, IAvailability availability, SalePrices sales, ShownRatings reviews) : IQueryHandler<GetShopProductsQuery, ShopProductsResponse>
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
        if (query.Kind?.Contains('\0') == true || query.Category?.Contains('\0') == true || query.Filters.Any(f => f.Contains('\0')))
        {
            return new ShopProductsResponse(0, []);
        }

        var products = db.Query<Product>().Where(p => p.IsOnline && p.Variants.Any(v => !v.IsArchived));
        if (query.VariantIds is { Count: > 0 } wanted)
        {
            products = products.Where(p => p.Variants.Any(v => wanted.Contains(v.Id)));
        }

        if (query.ProductIds is { Count: > 0 } remembered)
        {
            products = products.Where(p => remembered.Contains(p.Id));
        }

        if (!string.IsNullOrWhiteSpace(query.Kind))
        {
            products = products.Where(p => p.Type.Key == query.Kind);
        }

        if (!string.IsNullOrWhiteSpace(query.Category))
        {
            var shelf = db.Query<Category>().Where(c => c.Slug == query.Category).Select(c => c.Id);
            products = products.Where(p => db.Query<Category>().Any(c => c.Id == p.CategoryId && (shelf.Contains(c.Id) || shelf.Contains(c.ParentId!.Value))));
        }

        foreach (var word in ProductSearch.Plain(query.Search?[..Math.Min(query.Search.Length, 100)] ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(8))
        {
            products = products.Where(p => p.SearchText.Contains(word));
        }

        foreach (var values in query.Filters.Take(MaxFilters).GroupBy(f => f[..Math.Max(0, f.IndexOf('='))]).Select(g => g.ToList()))
        {
            products = products.Where(p => p.Facets.Any(f => values.Contains(f)));
        }

        var sale = await sales.LoadAsync(ct);
        if (query.OnSaleOnly && !sale.Online.Any(o => o.ProductId is null && o.Kind is null))
        {
            var (ids, kinds) = (sale.Online.Select(o => o.ProductId).OfType<Guid>().ToList(), sale.Online.Where(o => o.ProductId is null).Select(o => o.Kind).ToList());
            products = products.Where(p => ids.Contains(p.Id) || kinds.Contains(p.Type.Key));
        }

        if (query.InStockOnly)
        {
            // Last, so only the products that fit everything else are looked up.
            var candidates = await products.SelectMany(p => p.Variants).Where(v => !v.IsArchived).Select(v => v.Id).ToListAsync(ct);
            var inStock = (await availability.GetAsync(candidates, ct)).Keys.ToList();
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
        var skipped = (Math.Clamp(query.Page, 1, 10_000) - 1) * size;
        var shown = sorted.Skip(skipped).Take(size);
        List<Guid>? order = null;
        if (sale.Online.Count > 0 && query.Sort is ShopSort.Cheapest or ShopSort.Dearest)
        {
            // The database only knows the normal prices.
            var prices = (await products.Select(p => new { p.Id, p.Type.Key, Prices = p.Variants.Where(v => !v.IsArchived).Select(v => v.Price).ToList() }).ToListAsync(ct))
                .ConvertAll(p => (p.Id, Prices: p.Prices.ConvertAll(price => sale.InWebShop(price, p.Key, p.Id))));
            order = [.. (query.Sort == ShopSort.Cheapest ? prices.OrderBy(p => p.Prices.Min()) : prices.OrderByDescending(p => p.Prices.Max())).ThenBy(p => p.Id).Select(p => p.Id).Skip(skipped).Take(size)];
            shown = products.Where(p => order.Contains(p.Id));
        }

        else if (query is { VariantIds: { Count: > 0 } ranked, Sort: ShopSort.Newest })
        {
            // Whoever asks for certain products has put them into an order.
            var found = await products.Select(p => new { p.Id, Variants = p.Variants.Select(v => v.Id).ToList() }).ToListAsync(ct);
            order = [.. found.OrderBy(p => p.Variants.Min(v => ranked.IndexOf(v) is >= 0 and var at ? at : int.MaxValue)).Select(p => p.Id).Skip(skipped).Take(size)];
            shown = products.Where(p => order.Contains(p.Id));
        }

        var page = await shown
            .Select(p => new
            {
                p.Id, p.Slug, p.Name, p.Type.Key, Kind = p.Type.Name, p.ImageIds, p.Type.Extras, p.Type.Unit,
                Variants = p.Variants.Where(v => !v.IsArchived).Select(v => new { v.Id, v.Price }).ToList(),
            }).ToListAsync(ct);
        // Only what is on this page, because a big shop has many thousands of products.
        var available = await availability.GetAsync([.. page.SelectMany(p => p.Variants).Select(v => v.Id)], ct);
        var preorders = await availability.GetPreordersAsync([.. page.SelectMany(p => p.Variants).Select(v => v.Id).Where(id => !available.ContainsKey(id))], ct);
        var ratings = await reviews.GetAsync([.. page.Select(p => p.Id)], ct);
        return new ShopProductsResponse(total, (order is null ? page : [.. page.OrderBy(p => order.IndexOf(p.Id))]).ConvertAll(p =>
        {
            var (regular, prices) = (p.Variants.Min(v => v.Price), p.Variants.ConvertAll(v => sale.InWebShop(v.Price, p.Key, p.Id)));
            return new ShopProductSummary(p.Id, p.Slug!, p.Name, p.Kind, prices.Min(), prices.Max(), regular > prices.Min() ? regular : null,
                p.Variants.Any(v => available.ContainsKey(v.Id)), p.Variants.Count == 1 && !p.Extras.Any(e => e.Required) ? p.Variants[0].Id : null, p.ImageIds, p.Unit, p.Variants.All(v => !available.ContainsKey(v.Id)) && p.Variants.Any(v => preorders.ContainsKey(v.Id)), ratings.GetValueOrDefault(p.Id));
        }));
    }
}
