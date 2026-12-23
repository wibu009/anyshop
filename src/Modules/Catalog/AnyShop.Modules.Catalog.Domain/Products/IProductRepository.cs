namespace AnyShop.Modules.Catalog.Domain.Products;

public interface IProductRepository
{
    void Add(Product product);
    Task<Variant?> FindVariantAsync(Guid variantId, CancellationToken ct);

    /// <summary>Locks the variants until the transaction ends, in a fixed order, and then loads them.</summary>
    Task<IReadOnlyList<Variant>> LockVariantsAsync(IReadOnlyCollection<Guid> variantIds, CancellationToken ct);
}
