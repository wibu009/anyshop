using System.Collections.ObjectModel;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Application.ProductTypes;
using AnyShop.Modules.Catalog.Application.Recipes;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Catalog.Domain.Categories;
using AnyShop.Modules.Catalog.Domain.ProductTypes;
using AnyShop.Modules.Catalog.Domain.Products;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Catalog.Application;

internal sealed class CatalogService(IProductRepository products, IReadDb db, SalePrices sales, RecipeBook recipes) : ICatalog
{
    public async Task<Result<IReadOnlyDictionary<Guid, VariantInfo>>> GetVariantsAsync(
        IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
        await CompleteAsync(ids, await Variants.Where(v => ids.Contains(v.Id)).ToListAsync(ct), await sales.LoadAsync(ct), isLocked: false, ct);

    public async Task<Result<IReadOnlyDictionary<Guid, VariantInfo>>> LockVariantsAsync(
        IReadOnlyCollection<Guid> ids, CancellationToken ct, DateTimeOffset? pricesFrom = null)
    {
        // All in one step and in a fixed order, so a coffee and a receipt of milk never wait for each other in a circle.
        var found = await LockAsync();
        // The recipe got another ingredient while this waited. Its product is locked now, so it cannot happen twice.
        return !found.IsSuccess && found.Error == RecipeErrors.Changed ? await LockAsync() : found;

        async Task<Result<IReadOnlyDictionary<Guid, VariantInfo>>> LockAsync()
        {
            var all = ids.Union(await recipes.GetIngredientIdsAsync(ids, ct)).ToList();
            return await CompleteAsync(ids, await products.LockVariantsAsync(all, ct), await sales.LoadAsync(ct, pricesFrom), isLocked: true, ct);
        }
    }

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

    public async Task<IReadOnlyList<MenuProduct>> GetMenuAsync(CancellationToken ct)
    {
        var sale = await sales.LoadAsync(ct);
        var categories = (await db.Query<Category>().ToListAsync(ct)).ToDictionary(c => c.Id);
        var products = await db.Query<Product>().Include(p => p.Type).Include(p => p.Variants)
            .Where(p => p.IsOnline && !p.Type.IsIngredient && p.Type.TrackingMode != TrackingMode.Serial && p.Variants.Any(v => !v.IsArchived)).ToListAsync(ct);
        return
        [
            // As on the shelves of the web shop, and what has no category at the end.
            .. products.OrderBy(p => PlaceOf(p, c => c.Position)).ThenBy(p => GroupOf(p), StringComparer.Ordinal).ThenBy(p => p.Name, StringComparer.Ordinal)
                .Select(p => new MenuProduct(p.Id, p.Name, p.Description, GroupOf(p), p.ImageIds.Count > 0 ? p.ImageIds[0] : null,
                    [.. p.Variants.Where(v => !v.IsArchived).OrderBy(v => v.Position).Select(v => ToInfo(v, sale))])),
        ];

        string GroupOf(Product product) => product.CategoryId is { } id && categories.TryGetValue(id, out var category) ? category.Name : product.Type.Name;

        (int, int) PlaceOf(Product product, Func<Category, int> position) => product.CategoryId is not { } id || !categories.TryGetValue(id, out var category) ? (int.MaxValue, 0)
            : category.ParentId is { } parent && categories.TryGetValue(parent, out var above) ? (position(above), position(category) + 1) : (position(category), 0);
    }

    public async Task SetAverageCostAsync(Guid variantId, decimal averageCost, CancellationToken ct)
    {
        var variant = await products.FindVariantAsync(variantId, ct);
        variant!.ChangeAverageCost(averageCost);
    }

    private IQueryable<Variant> Variants => db.Query<Variant>().Include(v => v.Product).ThenInclude(p => p.Type);

    private async Task<Result<IReadOnlyDictionary<Guid, VariantInfo>>> CompleteAsync(
        IReadOnlyCollection<Guid> ids, IReadOnlyList<Variant> found, SalePrices.Calculator sale, bool isLocked, CancellationToken ct)
    {
        var madeOf = await recipes.LoadAsync([.. found.Where(v => ids.Contains(v.Id))], found, ct);
        var variants = found.ToDictionary(v => v.Id, v => ToInfo(v, sale, madeOf));
        if (isLocked && !madeOf.IngredientIds.All(variants.ContainsKey))
        {
            return RecipeErrors.Changed;
        }

        return ids.All(variants.ContainsKey)
            ? Result.From<IReadOnlyDictionary<Guid, VariantInfo>>(variants)
            : ProductErrors.VariantInRequestNotFound;
    }

    private static VariantInfo ToInfo(Variant v, SalePrices.Calculator sale, LoadedRecipes? madeOf = null)
    {
        var type = v.Product.Type;
        return new VariantInfo(v.Id, v.Product.Name, v.Sku, v.Price, v.AverageCost, type.DescribeOptions(v.OptionValues), type.TaxRate,
            type.TrackingMode == TrackingMode.Serial, v.IsArchived, v.Product.IsOnline)
        {
            HasStock = type.TrackingMode != TrackingMode.None, Extras = type.DescribeExtras(), IsIngredient = type.IsIngredient, Recipe = madeOf?.Of(v) ?? [],
            ExtraRecipes = madeOf?.OfExtras(v) ?? new Dictionary<string, IReadOnlyList<IngredientInfo>>(), ProductId = v.Product.Id, Kind = type.Key, Weight = v.Weight, CounterPrice = sale.AtCounter(v.Price, type.Key, v.Product.Id), WebPrice = sale.InWebShop(v.Price, type.Key, v.Product.Id),
        };
    }
}
