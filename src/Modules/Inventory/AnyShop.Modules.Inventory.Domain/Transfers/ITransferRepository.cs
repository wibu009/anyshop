namespace AnyShop.Modules.Inventory.Domain.Transfers;

public interface ITransferRepository
{
    Task<StockTransfer?> FindAsync(Guid id, CancellationToken ct);
    void Add(StockTransfer transfer);
}
