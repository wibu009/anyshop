namespace AnyShop.Modules.Catalog.Domain.ProductTypes;

public interface IProductTypeRepository
{
    Task<ProductType?> FindAsync(Guid id, CancellationToken ct);
    void Add(ProductType type);
}
