namespace AnyShop.Modules.Inventory.Domain.WriteOffs;

public interface IWriteOffRepository
{
    Task<StockWriteOff?> FindAsync(Guid id, CancellationToken ct);
    void Add(StockWriteOff writeOff);
}
