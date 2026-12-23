namespace AnyShop.Modules.Payments.Domain;

public interface IPaymentRepository
{
    /// <summary>Two refunds of one order take turns here, so the second one sees the first.</summary>
    Task<OrderAccount> LockAccountAsync(Guid orderId, CancellationToken ct);

    Task<Payment?> FindAsync(Guid id, CancellationToken ct);
    void Add(Payment payment);
    void Add(Refund refund);
}
