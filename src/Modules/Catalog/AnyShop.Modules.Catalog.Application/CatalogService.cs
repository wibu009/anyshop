using AnyShop.Modules.Configuration.Contracts;
using System.Collections.ObjectModel;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain.Results;
using AnyShop.Common.Domain;
using AnyShop.Modules.Catalog.Application.ProductTypes;
using AnyShop.Modules.Catalog.Application.Recipes;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Catalog.Domain.Categories;
using AnyShop.Modules.Catalog.Domain.ProductTypes;
using AnyShop.Modules.Catalog.Domain.Products;
using AnyShop.Modules.Catalog.Domain.Recipes;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Catalog.Application;

internal sealed class CatalogService(IProductRepository products, IReadDb db, IPriceList prices, RecipeBook recipes, ISettings settings, TimeProvider clock) : ICatalog
{
    /// <summary>Nobody reads a longer menu on a phone.</summary>
    private const int MostOnMenu = 1000;

    public async Task<Result<IReadOnlyDictionary<Guid, VariantInfo>>> GetVariantsAsync(
        IReadOnlyCollection<Guid> ids, CancellationToken ct)
    {
        var found = await Variants.Where(v => ids.Contains(v.Id)).ToListAsync(ct);
        if (found.Exists(v => v.Product.Type.TrackingMode == TrackingMode.Bundle))
        {
            var parts = (await recipes.GetIngredientIdsAsync(ids, ct)).Except(ids).ToList();
            found.AddRange(await Variants.Where(v => parts.Contains(v.Id)).ToListAsync(ct));
        }

        return await CompleteAsync(ids, found, isLocked: false, ct);
    }

    public async Task<Result<IReadOnlyDictionary<Guid, VariantInfo>>> LockVariantsAsync(
        IReadOnlyCollection<Guid> ids, CancellationToken ct)
    {
        // All in one step and in a fixed order, so a coffee and a receipt of milk never wait for each other in a circle.
        var found = await LockAsync();
        // The recipe got another ingredient while this waited. Its product is locked now, so it cannot happen twice.
        return !found.IsSuccess && found.Error == RecipeErrors.Changed ? await LockAsync() : found;

        async Task<Result<IReadOnlyDictionary<Guid, VariantInfo>>> LockAsync()
        {
            var all = ids.Union(await recipes.GetIngredientIdsAsync(ids, ct)).ToList();
            return await CompleteAsync(ids, await products.LockVariantsAsync(all, ct), isLocked: true, ct);
        }
    }

    public async Task<VariantInfo?> FindByCodeAsync(string code, CancellationToken ct)
    {
        var (barcode, sku) = (code.Trim(), code.Trim().ToUpperInvariant());
        var found = await Variants.Where(v => (v.Barcode == barcode && !v.IsArchived) || v.Sku == sku).ToListAsync(ct);
        return found.OrderByDescending(v => v.Barcode == barcode && !v.IsArchived).Select(v => ToInfo(v)).FirstOrDefault();
    }

    public async Task<IReadOnlyDictionary<string, Guid>> FindBySkusAsync(IReadOnlyCollection<string> skus, CancellationToken ct)
    {
        // SKUs are saved in capital letters. Somebody may have typed them in another way elsewhere.
        var asked = skus.ToLookup(s => s.Trim().ToUpperInvariant());
        var keys = asked.Select(g => g.Key).ToList();
        var found = await db.Query<Variant>().Where(v => keys.Contains(v.Sku) && !v.IsArchived && !v.Product.Type.IsIngredient).Select(v => new { v.Sku, v.Id }).ToListAsync(ct);
        return found.SelectMany(v => asked[v.Sku].Distinct().Select(sku => (sku, v.Id))).ToDictionary(p => p.sku, p => p.Id);
    }

    public async Task<IReadOnlyList<(VariantInfo Variant, string? Barcode)>> GetAllAsync(CancellationToken ct)
    {
        return (await Variants.OrderBy(v => v.Product.Name).ThenBy(v => v.Sku).ToListAsync(ct)).ConvertAll(v => (ToInfo(v), v.Barcode));
    }

    public async Task<IReadOnlyDictionary<Guid, string>> GetProductNamesAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) => ids.Count == 0
        ? ReadOnlyDictionary<Guid, string>.Empty : await db.Query<Product>().Where(p => ids.Contains(p.Id)).Select(p => new { p.Id, p.Name, p.Variants.OrderBy(v => v.Position).First().Sku }).ToDictionaryAsync(p => p.Id, p => $"{p.Name} ({p.Sku})", ct);

    public async Task<IReadOnlyList<Guid>> GetWithoutStockAsync(IReadOnlyCollection<Guid>? ids, CancellationToken ct) =>
        await db.Query<Variant>().Where(v => v.Product.Type.TrackingMode == TrackingMode.None && (ids == null || ids.Contains(v.Id))).Select(v => v.Id).ToListAsync(ct);

    public async Task<IReadOnlyDictionary<Guid, Preorder>> GetPreordersAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct)
    {
        // Nobody can promise a day that is over.
        var today = await GetTodayAsync(ct);
        return await db.Query<Variant>().Where(v => ids.Contains(v.Id) && v.Product.PreorderMost != null && v.Product.ExpectedOn >= today).Select(v => new { v.Id, v.Product.PreorderMost, v.Product.ExpectedOn })
            .ToDictionaryAsync(v => v.Id, v => new Preorder(v.PreorderMost!.Value, v.ExpectedOn!.Value), ct);
    }

    public async Task<ILookup<Guid, (Guid PartId, decimal Amount)>> GetBundlesAsync(IReadOnlyCollection<Guid>? ids, CancellationToken ct) =>
        (await db.Query<RecipeItem>().Where(r => r.VariantId != null && (ids == null || ids.Contains(r.VariantId.Value)) && db.Query<Variant>().Any(v => v.Id == r.VariantId && v.Product.Type.TrackingMode == TrackingMode.Bundle))
            .Select(r => new { r.VariantId, r.IngredientId, r.Amount }).ToListAsync(ct)).ToLookup(r => r.VariantId!.Value, r => (r.IngredientId, r.Amount));

    public async Task<IReadOnlyList<MenuProduct>> GetMenuAsync(Guid locationId, CancellationToken ct)
    {
        // Anybody with a picture of a code can ask for it, so it reads only what the menu shows.
        var products = await db.Query<Product>().Where(p => p.IsOnline && !p.Type.IsIngredient && p.Type.TrackingMode != TrackingMode.Serial && p.Type.Unit == UnitOfMeasure.Piece && p.Variants.Any(v => !v.IsArchived))
            .OrderBy(p => p.Id).Take(MostOnMenu).Select(p => new { p.Id, p.Name, p.Description, p.ImageIds, p.CategoryId, p.ProductTypeId }).ToListAsync(ct);
        var ids = products.ConvertAll(p => p.Id);
        var variants = (await db.Query<Variant>().Where(v => ids.Contains(v.ProductId) && !v.IsArchived).OrderBy(v => v.Position)
            .Select(v => new { v.Id, v.ProductId, v.OptionValues, v.Price }).ToListAsync(ct)).ToLookup(v => v.ProductId);
        var types = await db.Query<ProductType>().ToDictionaryAsync(t => t.Id, ct);
        var categories = await db.Query<Category>().ToDictionaryAsync(c => c.Id, ct);
        var kinds = products.ToDictionary(p => p.Id, p => types[p.ProductTypeId].Key);
        var now = await prices.GetAsync([.. variants.SelectMany(g => g).Select(v => new PricedQuantity(v.Id, v.ProductId, kinds[v.ProductId], v.Price, 0))], new PricePlace(locationId), ct);
        return
        [
            // As on the shelves of the web shop, and what has no category at the end.
            .. products.OrderBy(p => PlaceOf(p.CategoryId)).ThenBy(p => GroupOf(p.CategoryId, p.ProductTypeId), StringComparer.Ordinal).ThenBy(p => p.Name, StringComparer.Ordinal).Select(p =>
            {
                var type = types[p.ProductTypeId];
                return new MenuProduct(p.Id, p.Name, p.Description, GroupOf(p.CategoryId, p.ProductTypeId), p.ImageIds.Count > 0 ? p.ImageIds[0] : null, type.DescribeExtras(),
                    type.TrackingMode == TrackingMode.None || type.Extras.Count > 0,
                    [.. variants[p.Id].Select(v => new MenuVariant(v.Id, type.DescribeOptions(v.OptionValues), now[v.Id]))]);
            }),
        ];

        string GroupOf(Guid? categoryId, Guid typeId) => categoryId is { } id && categories.TryGetValue(id, out var category) ? category.PathIn(categories.Values) : types[typeId].Name;

        (int, int) PlaceOf(Guid? categoryId) => categoryId is not { } id || !categories.TryGetValue(id, out var category) ? (int.MaxValue, 0)
            : category.ParentId is { } parent && categories.TryGetValue(parent, out var above) ? (above.Position, category.Position + 1) : (category.Position, 0);
    }

    public async Task SetAverageCostAsync(Guid variantId, decimal averageCost, CancellationToken ct)
    {
        var variant = await products.FindVariantAsync(variantId, ct);
        variant!.ChangeAverageCost(averageCost);
    }

    private async Task<DateOnly> GetTodayAsync(CancellationToken ct) => (await BusinessCalendar.LoadAsync(settings, ct)).DayOf(clock.GetUtcNow());

    private IQueryable<Variant> Variants => db.Query<Variant>().Include(v => v.Product).ThenInclude(p => p.Type);

    private async Task<Result<IReadOnlyDictionary<Guid, VariantInfo>>> CompleteAsync(
        IReadOnlyCollection<Guid> ids, IReadOnlyList<Variant> found, bool isLocked, CancellationToken ct)
    {
        var madeOf = await recipes.LoadAsync([.. found.Where(v => ids.Contains(v.Id))], found, ct);
        var variants = found.ToDictionary(v => v.Id, v => ToInfo(v, madeOf));
        if (variants.Values.Any(v => v.PreorderMost > 0) && await GetTodayAsync(ct) is var today)
        {
            variants = variants.ToDictionary(v => v.Key, v => v.Value.ExpectedOn < today ? v.Value with { PreorderMost = 0 } : v.Value);
        }

        if (isLocked && !madeOf.IngredientIds.All(variants.ContainsKey))
        {
            return RecipeErrors.Changed;
        }

        return ids.All(variants.ContainsKey)
            ? Result.From<IReadOnlyDictionary<Guid, VariantInfo>>(variants)
            : ProductErrors.VariantInRequestNotFound;
    }

    private static VariantInfo ToInfo(Variant v, LoadedRecipes? madeOf = null)
    {
        var type = v.Product.Type;
        return new VariantInfo(v.Id, v.Product.Name, v.Sku, v.Price, v.AverageCost, type.DescribeOptions(v.OptionValues), type.TaxRate,
            type.TrackingMode == TrackingMode.Serial, v.IsArchived, v.Product.IsOnline)
        {
            HasStock = type.TrackingMode is not (TrackingMode.None or TrackingMode.Bundle), IsBundle = type.TrackingMode == TrackingMode.Bundle, HasBatches = type.TrackingMode == TrackingMode.Batch, Extras = type.DescribeExtras(), IsIngredient = type.IsIngredient, Recipe = madeOf?.Of(v) ?? [],
            ExtraRecipes = madeOf?.OfExtras(v) ?? new Dictionary<string, IReadOnlyList<IngredientInfo>>(), PreorderMost = v.Product.PreorderMost ?? 0, ExpectedOn = v.Product.ExpectedOn, ProductId = v.Product.Id, Kind = type.Key, Unit = type.Unit, WarrantyMonths = type.WarrantyMonths,
            Weight = v.Weight ?? (type.Unit == UnitOfMeasure.Kilogram ? 1000 : null),
        };
    }
}
