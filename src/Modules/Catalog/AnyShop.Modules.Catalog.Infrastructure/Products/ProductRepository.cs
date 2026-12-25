using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Catalog.Domain.ProductTypes;
using AnyShop.Modules.Catalog.Domain.Products;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Catalog.Infrastructure.Products;

internal sealed class ProductRepository(AnyShopDbContext db) : IProductRepository
{
    public void Add(Product product) => db.Add(product);

    public async Task<string> FindFreeSlugAsync(string name, CancellationToken ct)
    {
        var slug = ProductSearch.SlugOf(name);
        var taken = (await db.Set<Product>().Where(p => p.Slug == slug || p.Slug!.StartsWith(slug + "-")).Select(p => p.Slug!).ToListAsync(ct)).ToHashSet();
        var free = slug;
        for (var n = 2; taken.Contains(free); n++)
        {
            free = $"{slug}-{n}";
        }

        return free;
    }

    public async Task<IReadOnlyList<Product>> GetWithoutSlugAsync(int count, CancellationToken ct) =>
        await db.Set<Product>().Include(p => p.Type).Include(p => p.Variants).Where(p => p.Slug == null).OrderBy(p => p.Id).Take(count).ToListAsync(ct);

    public async Task<Product?> LockAsync(Guid id, CancellationToken ct)
    {
        // The type first, as when a product is created: then a configuration cannot be published at the same moment.
        await db.LockRowsAsync<ProductType>(await db.Set<Product>().Where(p => p.Id == id).Select(p => p.ProductTypeId).ToListAsync(ct), ct);
        await db.LockRowsAsync<Product>([id], ct);
        return await db.Set<Product>().Include(p => p.Type).Include(p => p.Variants).SingleOrDefaultAsync(p => p.Id == id, ct);
    }

    public async Task<IReadOnlyList<Product>> LoadAsync(IReadOnlyCollection<Guid> ids, bool isLocked, CancellationToken ct)
    {
        if (isLocked)
        {
            await db.LockRowsAsync<ProductType>(await db.Set<Product>().Where(p => ids.Contains(p.Id)).Select(p => p.ProductTypeId).Distinct().ToListAsync(ct), ct);
            await db.LockRowsAsync<Product>(ids, ct);
            await db.LockRowsAsync<Variant>(await db.Set<Variant>().Where(v => ids.Contains(v.ProductId)).Select(v => v.Id).ToListAsync(ct), ct);
        }

        return await db.Set<Product>().Include(p => p.Type).Include(p => p.Variants).Where(p => ids.Contains(p.Id)).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<string>> GetSlugsAsync(CancellationToken ct) => await db.Set<Product>().Where(p => p.Slug != null).Select(p => p.Slug!).ToListAsync(ct);

    public async Task<IReadOnlyList<string>> GetSkusLikeAsync(string productSku, CancellationToken ct)
    {
        // A long SKU is shortened to make room for the options, so only its beginning is certain.
        var beginning = productSku[..Math.Min(productSku.Length, 20)];
        return await db.Set<Variant>().Where(v => v.Sku.StartsWith(beginning)).Select(v => v.Sku).ToListAsync(ct);
    }

    public async Task<Variant?> FindVariantAsync(Guid variantId, CancellationToken ct) =>
        await db.Set<Variant>().FindAsync([variantId], ct);

    public Task<bool> AnyOnlineAsync(Guid productTypeId, CancellationToken ct) => db.Set<Product>().AnyAsync(p => p.ProductTypeId == productTypeId && p.IsOnline, ct);

    public Task<bool> AnyPreorderAsync(Guid productTypeId, CancellationToken ct) => db.Set<Product>().AnyAsync(p => p.ProductTypeId == productTypeId && p.PreorderMost != null, ct);

    public Task<int> CountByTypeAsync(Guid productTypeId, CancellationToken ct) =>
        db.Set<Product>().CountAsync(p => p.ProductTypeId == productTypeId, ct);

    // LINQ cannot look inside the JSON of a converted column.
    public Task<bool> AnyWithAttributeAsync(Guid productTypeId, string attributeKey, CancellationToken ct) =>
        db.Database.SqlQuery<bool>(
            $"""
            SELECT EXISTS (
                SELECT 1 FROM products WHERE product_type_id = {productTypeId} AND jsonb_exists(attributes, {attributeKey})) AS "Value"
            """).SingleAsync(ct);

    public Task<string?> FindUsedChoiceAsync(
        Guid productTypeId, string attributeKey, IReadOnlyCollection<string> choices, CancellationToken ct) =>
        db.Database.SqlQuery<string?>(
            $"""
            SELECT attributes ->> {attributeKey} AS "Value" FROM products
            WHERE product_type_id = {productTypeId} AND attributes ->> {attributeKey} = ANY({choices.ToArray()}) LIMIT 1
            """).FirstOrDefaultAsync(ct);

    public async Task<IReadOnlyList<Guid>> GetVariantIdsAsync(IReadOnlyCollection<string> productTypeKeys, CancellationToken ct) =>
        await db.Set<Variant>().Where(v => productTypeKeys.Contains(v.Product.Type.Key)).Select(v => v.Id).ToListAsync(ct);

    public async Task<IReadOnlyList<Variant>> LockVariantsAsync(IReadOnlyCollection<Guid> variantIds, CancellationToken ct)
    {
        await db.LockRowsAsync<Variant>(variantIds, ct);
        return await db.Set<Variant>().Include(v => v.Product).ThenInclude(p => p.Type)
            .Where(v => variantIds.Contains(v.Id)).ToListAsync(ct);
    }
}
