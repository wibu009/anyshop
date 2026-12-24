using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Domain.Categories;
using AnyShop.Modules.Catalog.Domain.Products;
using AnyShop.Modules.Storefront.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Catalog.Application.Shop.GetShopCategories;

/// <summary>The categories in which the web shop has something, in the order of the shop.</summary>
[Public]
public sealed record GetShopCategoriesQuery : IQuery<IReadOnlyList<ShopCategory>>;

/// <param name="Parent">The address of the one that it is in.</param>
/// <param name="Products">With the ones inside of it.</param>
public sealed record ShopCategory(string Slug, string Name, string? Parent, int Products);

internal sealed class GetShopCategoriesQueryHandler(IReadDb db, IWebShop shop) : IQueryHandler<GetShopCategoriesQuery, IReadOnlyList<ShopCategory>>
{
    public async Task<Result<IReadOnlyList<ShopCategory>>> HandleAsync(GetShopCategoriesQuery query, CancellationToken ct)
    {
        if (!await shop.IsVisibleAsync(ct))
        {
            return ShopErrors.Closed;
        }

        var all = await db.Query<Category>().OrderBy(c => c.Position).ThenBy(c => c.Name).ToListAsync(ct);
        var counts = await db.Query<Product>().Where(p => p.IsOnline && p.CategoryId != null && p.Variants.Any(v => !v.IsArchived))
            .GroupBy(p => p.CategoryId!.Value).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Key, g => g.Count, ct);
        return all.Select(c => new ShopCategory(c.Slug, c.Name, all.Find(p => p.Id == c.ParentId)?.Slug, all.Where(inner => inner.Id == c.Id || inner.ParentId == c.Id).Sum(inner => counts.GetValueOrDefault(inner.Id))))
            .Where(c => c.Products > 0).ToList();
    }
}
