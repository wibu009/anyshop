namespace AnyShop.Modules.Catalog.Contracts;

/// <summary>What customers say about products. The module with the orders knows who bought them.</summary>
public interface IProductRatings
{
    /// <returns>Only products with reviews.</returns>
    Task<IReadOnlyDictionary<Guid, ProductRating>> GetAsync(IReadOnlyCollection<Guid> productIds, CancellationToken ct);
}

/// <param name="Average">1 to 5, with one decimal place.</param>
public sealed record ProductRating(decimal Average, int Count);
