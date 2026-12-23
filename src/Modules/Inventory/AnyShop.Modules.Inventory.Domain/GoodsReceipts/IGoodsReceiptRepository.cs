namespace AnyShop.Modules.Inventory.Domain.GoodsReceipts;

public interface IGoodsReceiptRepository
{
    Task<GoodsReceipt?> FindAsync(Guid id, CancellationToken ct);
    void Add(GoodsReceipt receipt);
}
