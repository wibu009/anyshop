namespace AnyShop.Modules.Payments.Domain;

public interface IPaymentRepository
{
    /// <summary>Two refunds of one order take turns here, so the second one sees the first.</summary>
    Task<OrderAccount> LockAccountAsync(Guid orderId, CancellationToken ct);

    Task<Payment?> FindAsync(Guid id, CancellationToken ct);
    Task<TransferReference?> FindReferenceAsync(Guid paymentId, CancellationToken ct);
    Task ForgetReferencesAsync(Guid orderId, CancellationToken ct);
    void Add(TransferReference reference);
    void Add(Payment payment);
    void Add(Refund refund);
}
