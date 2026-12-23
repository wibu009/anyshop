using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Catalog.Domain.Products;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Catalog.Infrastructure.Products;

internal sealed class ProductRepository(AnyShopDbContext db) : IProductRepository
{
    public void Add(Product product) => db.Add(product);

    public async Task<Variant?> FindVariantAsync(Guid variantId, CancellationToken ct) =>
        await db.Set<Variant>().FindAsync([variantId], ct);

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

    public async Task<IReadOnlyList<Variant>> LockVariantsAsync(IReadOnlyCollection<Guid> variantIds, CancellationToken ct)
    {
        await db.LockRowsAsync<Variant>(variantIds, ct);
        return await db.Set<Variant>().Include(v => v.Product).Where(v => variantIds.Contains(v.Id)).ToListAsync(ct);
    }
}
