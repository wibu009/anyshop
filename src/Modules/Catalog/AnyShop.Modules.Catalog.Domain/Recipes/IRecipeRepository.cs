namespace AnyShop.Modules.Catalog.Domain.Recipes;

public interface IRecipeRepository
{
    Task<IReadOnlyList<RecipeItem>> GetForVariantAsync(Guid variantId, CancellationToken ct);
    Task<IReadOnlyList<RecipeItem>> GetForExtraAsync(Guid productTypeId, string extraId, CancellationToken ct);

    /// <summary>Whether products of the type have a recipe or are in one.</summary>
    Task<bool> AnyForTypeAsync(Guid productTypeId, CancellationToken ct);

    /// <summary>The extras of the type that have a recipe, also those that the type does not offer now.</summary>
    Task<IReadOnlyList<string>> GetExtraIdsAsync(Guid productTypeId, CancellationToken ct);

    /// <summary>A recipe is changed as a whole. Sales have copied its cost and moved its ingredients, so nothing points to it.</summary>
    void Replace(IEnumerable<RecipeItem> old, IEnumerable<RecipeItem> items);
}
