using System.Collections.ObjectModel;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Catalog.Domain.ProductTypes;
using AnyShop.Modules.Catalog.Domain.Products;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Catalog.Application;

internal sealed class CatalogService(IProductRepository products, IReadDb db) : ICatalog
{
    public async Task<Result<IReadOnlyDictionary<Guid, VariantInfo>>> GetVariantsAsync(
        IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
        Complete(ids, await Variants.Where(v => ids.Contains(v.Id)).ToListAsync(ct));

    public async Task<Result<IReadOnlyDictionary<Guid, VariantInfo>>> LockVariantsAsync(
        IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
        Complete(ids, await products.LockVariantsAsync(ids, ct));

    public async Task<VariantInfo?> FindByCodeAsync(string code, CancellationToken ct)
    {
        var (barcode, sku) = (code.Trim(), code.Trim().ToUpperInvariant());
        var found = await Variants.Where(v => (v.Barcode == barcode && !v.IsArchived) || v.Sku == sku).ToListAsync(ct);
        return found.OrderByDescending(v => v.Barcode == barcode && !v.IsArchived).Select(ToInfo).FirstOrDefault();
    }

    public async Task<IReadOnlyList<(VariantInfo Variant, string? Barcode)>> GetAllAsync(CancellationToken ct) =>
        (await Variants.OrderBy(v => v.Product.Name).ThenBy(v => v.Sku).ToListAsync(ct)).ConvertAll(v => (ToInfo(v), v.Barcode));

    public async Task SetAverageCostAsync(Guid variantId, decimal averageCost, CancellationToken ct)
    {
        var variant = await products.FindVariantAsync(variantId, ct);
        variant!.ChangeAverageCost(averageCost);
    }

    private IQueryable<Variant> Variants => db.Query<Variant>().Include(v => v.Product).ThenInclude(p => p.Type);

    private static Result<IReadOnlyDictionary<Guid, VariantInfo>> Complete(IReadOnlyCollection<Guid> ids, IEnumerable<Variant> found)
    {
        var variants = found.ToDictionary(v => v.Id, ToInfo);
        return ids.All(variants.ContainsKey)
            ? Result.From<IReadOnlyDictionary<Guid, VariantInfo>>(variants)
            : ProductErrors.VariantInRequestNotFound;
    }

    private static VariantInfo ToInfo(Variant v)
    {
        var type = v.Product.Type;
        return new VariantInfo(v.Id, v.Product.Name, v.Sku, v.Price, v.AverageCost, type.DescribeOptions(v.OptionValues), type.TaxRate,
            type.TrackingMode == TrackingMode.Serial, v.IsArchived, v.Product.IsOnline);
    }
}
