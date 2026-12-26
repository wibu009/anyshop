using AnyShop.Common.Application.Data;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Catalog.Domain.Categories;
using AnyShop.Modules.Catalog.Domain.Products;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Catalog.Application.Shop;

internal sealed class ShownGoods(IReadDb db, SalePrices sales, IAvailability availability, ShownRatings ratings) : IShownGoods
{
    private IQueryable<Product> Shown => db.Query<Product>().Where(p => p.IsOnline && p.Slug != null && p.Variants.Any(v => !v.IsArchived));

    /// <summary>The web shop does not know a category without goods, so nobody hears its name.</summary>
    private IQueryable<Category> ShownCategories =>
        db.Query<Category>().Where(c => Shown.Any(p => p.CategoryId == c.Id || db.Query<Category>().Any(below => below.Id == p.CategoryId && below.ParentId == c.Id)));

    public async Task<ShownProduct?> FindProductAsync(string slug, CancellationToken ct)
    {
        if (await Shown.Where(p => p.Slug == slug).Select(p => new
        {
            p.Id, p.Name, p.Description, p.ImageIds, p.Type.Key, Variants = p.Variants.Where(v => !v.IsArchived).Select(v => new { v.Id, v.Price }).ToList(),
        }).SingleOrDefaultAsync(ct) is not { } product)
        {
            return null;
        }

        var sale = await sales.LoadAsync(ct);
        var prices = product.Variants.ConvertAll(v => sale.InWebShop(v.Price, product.Key, product.Id));
        var left = await availability.GetAsync(product.Variants.ConvertAll(v => v.Id), ct);
        return new ShownProduct(slug, product.Name, product.Description, product.ImageIds.Count > 0 ? product.ImageIds[0] : null, prices.Min(), prices.Max(), left.Values.Any(q => q > 0),
            !left.Values.Any(q => q > 0) && (await availability.GetPreordersAsync(product.Variants.ConvertAll(v => v.Id), ct)).Count > 0, (await ratings.GetAsync([product.Id], ct)).GetValueOrDefault(product.Id));
    }

    public Task<string?> FindCategoryAsync(string slug, CancellationToken ct) => ShownCategories.Where(c => c.Slug == slug).Select(c => (string?)c.Name).SingleOrDefaultAsync(ct);

    public async Task<IReadOnlyList<string>> GetProductSlugsAsync(int most, CancellationToken ct) =>
        await Shown.OrderByDescending(p => p.Id).Select(p => p.Slug!).Take(most).ToListAsync(ct);

    public async Task<IReadOnlyList<string>> GetCategorySlugsAsync(CancellationToken ct) =>
        await ShownCategories.OrderBy(c => c.Slug).Select(c => c.Slug).ToListAsync(ct);
}
