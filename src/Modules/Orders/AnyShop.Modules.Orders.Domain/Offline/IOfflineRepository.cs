namespace AnyShop.Modules.Orders.Domain.Offline;

public interface IOfflineRepository
{
    Task<OfflineTill?> FindTillAsync(Guid id, CancellationToken ct);
    Task<int> NextTillNumberAsync(CancellationToken ct);
    Task<OfflineSale?> FindSaleAsync(Guid id, CancellationToken ct);
    void Add(OfflineTill till);
    void Add(OfflineSale sale);
}
