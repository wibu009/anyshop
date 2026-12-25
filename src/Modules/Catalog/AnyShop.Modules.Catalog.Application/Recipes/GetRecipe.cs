using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Domain.Products;
using AnyShop.Modules.Catalog.Domain.Recipes;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Catalog.Application.Recipes;

/// <summary>What the variants of a product and the extras of its type are made of.</summary>
[Requires(Permission.ManageProducts, Permission.MakeOrders)]
public sealed record GetRecipeQuery(Guid ProductId) : IQuery<IReadOnlyList<RecipeResponse>>;

/// <summary>Either of a variant or of an extra.</summary>
public sealed record RecipeResponse(Guid? VariantId, string? ExtraId, IReadOnlyList<RecipePart> Items);

public sealed record RecipePart(Guid IngredientId, decimal Amount);

internal sealed class GetRecipeQueryHandler(IReadDb db) : IQueryHandler<GetRecipeQuery, IReadOnlyList<RecipeResponse>>
{
    public async Task<Result<IReadOnlyList<RecipeResponse>>> HandleAsync(GetRecipeQuery query, CancellationToken ct)
    {
        var items = await db.Query<RecipeItem>()
            .Where(r => db.Query<Variant>().Any(v => v.ProductId == query.ProductId && (v.Id == r.VariantId || v.Product.ProductTypeId == r.ProductTypeId))).OrderBy(r => r.Position).ToListAsync(ct);
        return Result.From<IReadOnlyList<RecipeResponse>>(
            [.. items.GroupBy(i => (i.VariantId, i.ExtraId)).Select(g => new RecipeResponse(g.Key.VariantId, g.Key.ExtraId, [.. g.Select(i => new RecipePart(i.IngredientId, i.Amount))]))]);
    }
}
