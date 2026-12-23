namespace AnyShop.Modules.Payments.Domain;

public interface ITransferRefundRepository
{
    Task<RefundRequest?> FindAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<RefundRequest>> GetByOrderAsync(Guid orderId, CancellationToken ct);
    void Add(RefundRequest request);
}
