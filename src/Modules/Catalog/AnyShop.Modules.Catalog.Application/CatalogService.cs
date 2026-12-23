using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Catalog.Domain.Products;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Catalog.Application;

internal sealed class CatalogService(IProductRepository products, IReadDb db) : ICatalog
{
    public async Task<Result<IReadOnlyDictionary<Guid, VariantInfo>>> GetVariantsAsync(
        IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
        Complete(ids, await db.Query<Variant>()
            .Where(v => ids.Contains(v.Id))
            .Select(v => new VariantInfo(v.Id, v.Product.Name, v.Sku, v.Price, v.AverageCost))
            .ToListAsync(ct));

    public async Task<Result<IReadOnlyDictionary<Guid, VariantInfo>>> LockVariantsAsync(
        IReadOnlyCollection<Guid> ids, CancellationToken ct)
    {
        var variants = await products.LockVariantsAsync(ids, ct);
        return Complete(ids, variants.Select(v => new VariantInfo(v.Id, v.Product.Name, v.Sku, v.Price, v.AverageCost)));
    }

    public async Task SetAverageCostAsync(Guid variantId, decimal averageCost, CancellationToken ct)
    {
        var variant = await products.FindVariantAsync(variantId, ct);
        variant!.ChangeAverageCost(averageCost);
    }

    private static Result<IReadOnlyDictionary<Guid, VariantInfo>> Complete(
        IReadOnlyCollection<Guid> ids, IEnumerable<VariantInfo> found)
    {
        var variants = found.ToDictionary(v => v.Id);
        return ids.All(variants.ContainsKey)
            ? Result.From<IReadOnlyDictionary<Guid, VariantInfo>>(variants)
            : ProductErrors.VariantInRequestNotFound;
    }
}
