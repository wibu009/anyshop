namespace AnyShop.Modules.Catalog.Contracts;

/// <summary>What everybody may know about the goods of the web shop, for search engines and for links that people share.</summary>
public interface IShownGoods
{
    /// <param name="slug">The address of the product in the web shop.</param>
    Task<ShownProduct?> FindProductAsync(string slug, CancellationToken ct);

    /// <returns>The name of a category with something in it.</returns>
    Task<string?> FindCategoryAsync(string slug, CancellationToken ct);

    /// <summary>The newest products first.</summary>
    Task<IReadOnlyList<string>> GetProductSlugsAsync(int most, CancellationToken ct);

    /// <summary>Only categories with something in them.</summary>
    Task<IReadOnlyList<string>> GetCategorySlugsAsync(CancellationToken ct);
}

/// <param name="Price">The lowest one of its variants in the web shop.</param>
/// <param name="IsPreorder">Nothing is left, but customers can order it before it is there.</param>
/// <param name="HighestPrice">The same if all variants cost the same.</param>
public sealed record ShownProduct(string Slug, string Name, string Description, Guid? ImageId, decimal Price, decimal HighestPrice, bool IsAvailable, bool IsPreorder, ProductRating? Rating);
