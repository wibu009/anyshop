namespace AnyShop.Modules.Catalog.Domain.Products;

public interface IProductRepository
{
    void Add(Product product);
    Task<Variant?> FindVariantAsync(Guid variantId, CancellationToken ct);

    Task<int> CountByTypeAsync(Guid productTypeId, CancellationToken ct);

    /// <summary>Whether a product of the type has a value for the attribute.</summary>
    Task<bool> AnyWithAttributeAsync(Guid productTypeId, string attributeKey, CancellationToken ct);

    /// <summary>One of the given choices that a product of the type uses, or null.</summary>
    Task<string?> FindUsedChoiceAsync(Guid productTypeId, string attributeKey, IReadOnlyCollection<string> choices, CancellationToken ct);

    /// <summary>Locks the variants until the transaction ends, in a fixed order, and then loads them.</summary>
    Task<IReadOnlyList<Variant>> LockVariantsAsync(IReadOnlyCollection<Guid> variantIds, CancellationToken ct);
}
