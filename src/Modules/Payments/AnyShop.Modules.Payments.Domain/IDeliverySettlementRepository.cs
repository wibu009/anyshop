namespace AnyShop.Modules.Payments.Domain;

public interface IDeliverySettlementRepository
{
    Task<DeliverySettlement?> FindAsync(Guid id, CancellationToken ct);

    /// <summary>Those of the payments that carriers collected and still owe.</summary>
    Task<IReadOnlyList<Payment>> GetOwedAsync(IReadOnlyCollection<Guid> paymentIds, CancellationToken ct);

    /// <summary>Those of the refunds that a marketplace paid and has not taken off from a payout yet.</summary>
    Task<IReadOnlyList<Refund>> GetOwedRefundsAsync(IReadOnlyCollection<Guid> refundIds, CancellationToken ct);
    void Add(DeliverySettlement settlement);
}
