using AnyShop.Common.Application.Data;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Catalog.Domain.Products;
using AnyShop.Modules.Catalog.Domain.Recipes;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Catalog.Application.Recipes;

/// <summary>Finds what variants are made of.</summary>
internal sealed class RecipeBook(IReadDb db)
{
    /// <summary>Everything that these variants and the extras of their types can take out of the stock.</summary>
    public async Task<IReadOnlyList<Guid>> GetIngredientIdsAsync(IReadOnlyCollection<Guid> variantIds, CancellationToken ct) =>
        await db.Query<RecipeItem>()
            .Where(r => variantIds.Contains(r.VariantId!.Value) || db.Query<Variant>().Any(v => variantIds.Contains(v.Id) && v.Product.ProductTypeId == r.ProductTypeId))
            .Select(r => r.IngredientId).Distinct().ToListAsync(ct);

    /// <param name="locked">Variants that the transaction holds already, with the cost of now.</param>
    public async Task<LoadedRecipes> LoadAsync(IReadOnlyCollection<Variant> variants, IEnumerable<Variant> locked, CancellationToken ct)
    {
        var (ids, typeIds) = (variants.Select(v => v.Id).ToList(), variants.Select(v => v.Product.ProductTypeId).Distinct().ToList());
        var items = await db.Query<RecipeItem>().Where(r => ids.Contains(r.VariantId!.Value) || typeIds.Contains(r.ProductTypeId!.Value)).OrderBy(r => r.Position).ToListAsync(ct);
        if (items.Count == 0)
        {
            return LoadedRecipes.None;
        }

        var known = locked.ToDictionary(v => v.Id);
        var missing = items.Select(i => i.IngredientId).Where(id => !known.ContainsKey(id)).Distinct().ToList();
        foreach (var v in await db.Query<Variant>().Include(v => v.Product).ThenInclude(p => p.Type).Where(v => missing.Contains(v.Id)).ToListAsync(ct))
        {
            known[v.Id] = v;
        }

        return new LoadedRecipes(items, known);
    }
}

/// <summary>What some variants are made of, with what it costs now.</summary>
internal sealed class LoadedRecipes(IReadOnlyList<RecipeItem> items, IReadOnlyDictionary<Guid, Variant> goods)
{
    public static readonly LoadedRecipes None = new([], new Dictionary<Guid, Variant>());

    public IEnumerable<Guid> IngredientIds => items.Select(i => i.IngredientId);

    public IReadOnlyList<IngredientInfo> Of(Variant variant) => [.. items.Where(i => i.VariantId == variant.Id).Select(ToInfo)];

    /// <summary>By the ID of the extra, such as <c>topping/pearls</c>.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<IngredientInfo>> OfExtras(Variant variant) =>
        items.Where(i => i.ProductTypeId == variant.Product.ProductTypeId).GroupBy(i => i.ExtraId!).ToDictionary(g => g.Key, g => (IReadOnlyList<IngredientInfo>)[.. g.Select(ToInfo)]);

    private IngredientInfo ToInfo(RecipeItem item)
    {
        var goodsOf = goods[item.IngredientId];
        var options = goodsOf.Product.Type.DescribeOptions(goodsOf.OptionValues);
        return new IngredientInfo(item.IngredientId, item.Amount, goodsOf.AverageCost, options.Length > 0 ? $"{goodsOf.Product.Name} ({options})" : goodsOf.Product.Name);
    }
}
