namespace AnyShop.Modules.Inventory.Domain.Suppliers;

public interface ISupplierRepository
{
    Task<Supplier?> FindAsync(Guid id, CancellationToken ct);
    void Add(Supplier supplier);
    Task<SupplierReturn?> FindReturnAsync(Guid id, CancellationToken ct);
    void Add(SupplierReturn goodsReturn);
}
