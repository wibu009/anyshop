namespace AnyShop.Modules.Catalog.Domain.Products;

public interface IProductRepository
{
    void Add(Product product);

    /// <summary>An address for the name that no product has, such as <c>dune</c> or <c>dune-2</c>.</summary>
    Task<string> FindFreeSlugAsync(string name, CancellationToken ct);

    Task<IReadOnlyList<Product>> GetWithoutSlugAsync(int count, CancellationToken ct);

    /// <summary>Locks the product until the transaction ends and loads it with its type and variants.</summary>
    Task<Product?> LockAsync(Guid id, CancellationToken ct);

    /// <summary>The same for many products at once. Without the lock, only to look at them.</summary>
    Task<IReadOnlyList<Product>> LoadAsync(IReadOnlyCollection<Guid> ids, bool isLocked, CancellationToken ct);

    Task<IReadOnlyList<string>> GetSlugsAsync(CancellationToken ct);

    /// <summary>SKUs in the shop that could clash with a new variant of a product with this SKU.</summary>
    Task<IReadOnlyList<string>> GetSkusLikeAsync(string productSku, CancellationToken ct);

    Task<Variant?> FindVariantAsync(Guid variantId, CancellationToken ct);

    /// <summary>Whether customers of the web shop see a product of the type.</summary>
    Task<bool> AnyOnlineAsync(Guid productTypeId, CancellationToken ct);

    /// <summary>Something that customers can order before it is there.</summary>
    Task<bool> AnyPreorderAsync(Guid productTypeId, CancellationToken ct);

    Task<int> CountByTypeAsync(Guid productTypeId, CancellationToken ct);

    /// <summary>Whether a product of the type has a value for the attribute.</summary>
    Task<bool> AnyWithAttributeAsync(Guid productTypeId, string attributeKey, CancellationToken ct);

    /// <summary>One of the given choices that a product of the type uses, or null.</summary>
    Task<string?> FindUsedChoiceAsync(Guid productTypeId, string attributeKey, IReadOnlyCollection<string> choices, CancellationToken ct);

    Task<IReadOnlyList<Guid>> GetVariantIdsAsync(IReadOnlyCollection<string> productTypeKeys, CancellationToken ct);

    /// <summary>
    /// Locks the variants until the transaction ends, in a fixed order, and then loads them with their product and type.
    /// </summary>
    Task<IReadOnlyList<Variant>> LockVariantsAsync(IReadOnlyCollection<Guid> variantIds, CancellationToken ct);
}
