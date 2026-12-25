using System.Collections.ObjectModel;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Application.ProductTypes;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Catalog.Domain.ProductTypes;
using AnyShop.Modules.Catalog.Domain.Products;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Catalog.Application;

internal sealed class CatalogService(IProductRepository products, IReadDb db, SalePrices sales) : ICatalog
{
    public async Task<Result<IReadOnlyDictionary<Guid, VariantInfo>>> GetVariantsAsync(
        IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
        Complete(ids, await Variants.Where(v => ids.Contains(v.Id)).ToListAsync(ct), await sales.LoadAsync(ct));

    public async Task<Result<IReadOnlyDictionary<Guid, VariantInfo>>> LockVariantsAsync(
        IReadOnlyCollection<Guid> ids, CancellationToken ct, DateTimeOffset? pricesFrom = null) =>
        Complete(ids, await products.LockVariantsAsync(ids, ct), await sales.LoadAsync(ct, pricesFrom));

    public async Task<VariantInfo?> FindByCodeAsync(string code, CancellationToken ct)
    {
        var (barcode, sku) = (code.Trim(), code.Trim().ToUpperInvariant());
        var found = await Variants.Where(v => (v.Barcode == barcode && !v.IsArchived) || v.Sku == sku).ToListAsync(ct);
        var sale = await sales.LoadAsync(ct);
        return found.OrderByDescending(v => v.Barcode == barcode && !v.IsArchived).Select(v => ToInfo(v, sale)).FirstOrDefault();
    }

    public async Task<IReadOnlyList<(VariantInfo Variant, string? Barcode)>> GetAllAsync(CancellationToken ct)
    {
        var sale = await sales.LoadAsync(ct);
        return (await Variants.OrderBy(v => v.Product.Name).ThenBy(v => v.Sku).ToListAsync(ct)).ConvertAll(v => (ToInfo(v, sale), v.Barcode));
    }

    public async Task<IReadOnlyDictionary<Guid, string>> GetProductNamesAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) => ids.Count == 0
        ? ReadOnlyDictionary<Guid, string>.Empty : await db.Query<Product>().Where(p => ids.Contains(p.Id)).Select(p => new { p.Id, p.Name, p.Variants.OrderBy(v => v.Position).First().Sku }).ToDictionaryAsync(p => p.Id, p => $"{p.Name} ({p.Sku})", ct);

    public async Task<IReadOnlyList<Guid>> GetWithoutStockAsync(IReadOnlyCollection<Guid>? ids, CancellationToken ct) =>
        await db.Query<Variant>().Where(v => v.Product.Type.TrackingMode == TrackingMode.None && (ids == null || ids.Contains(v.Id))).Select(v => v.Id).ToListAsync(ct);

    public async Task SetAverageCostAsync(Guid variantId, decimal averageCost, CancellationToken ct)
    {
        var variant = await products.FindVariantAsync(variantId, ct);
        variant!.ChangeAverageCost(averageCost);
    }

    private IQueryable<Variant> Variants => db.Query<Variant>().Include(v => v.Product).ThenInclude(p => p.Type);

    private static Result<IReadOnlyDictionary<Guid, VariantInfo>> Complete(IReadOnlyCollection<Guid> ids, IEnumerable<Variant> found, SalePrices.Calculator sale)
    {
        var variants = found.ToDictionary(v => v.Id, v => ToInfo(v, sale));
        return ids.All(variants.ContainsKey)
            ? Result.From<IReadOnlyDictionary<Guid, VariantInfo>>(variants)
            : ProductErrors.VariantInRequestNotFound;
    }

    private static VariantInfo ToInfo(Variant v, SalePrices.Calculator sale)
    {
        var type = v.Product.Type;
        return new VariantInfo(v.Id, v.Product.Name, v.Sku, v.Price, v.AverageCost, type.DescribeOptions(v.OptionValues), type.TaxRate,
            type.TrackingMode == TrackingMode.Serial, v.IsArchived, v.Product.IsOnline)
        {
            HasStock = type.TrackingMode != TrackingMode.None, Extras = type.DescribeExtras(), ProductId = v.Product.Id, Kind = type.Key, Weight = v.Weight, CounterPrice = sale.AtCounter(v.Price, type.Key, v.Product.Id), WebPrice = sale.InWebShop(v.Price, type.Key, v.Product.Id),
        };
    }
}
