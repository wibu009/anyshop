namespace AnyShop.Modules.Orders.Domain.Returns;

public interface IReturnRepository
{
    Task<Return?> FindAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyCollection<Guid>> GetReturnedLineIdsAsync(Guid orderId, CancellationToken ct);
    void Add(Return goodsReturn);
}
