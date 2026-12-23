namespace AnyShop.Modules.Catalog.Domain.ProductTypes;

public interface IProductTypeRepository
{
    Task<IReadOnlyList<ProductType>> GetAllAsync(CancellationToken ct);

    /// <summary>
    /// Locks the type until the transaction ends and loads it, so it cannot change while a product is being created.
    /// </summary>
    Task<ProductType?> LockAsync(Guid id, CancellationToken ct);

    Task LockAsync(IReadOnlyCollection<string> keys, CancellationToken ct);

    void Add(ProductType type);
}
