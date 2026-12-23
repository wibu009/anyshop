namespace AnyShop.Modules.Payments.Domain;

public interface IDeliverySettlementRepository
{
    Task<DeliverySettlement?> FindAsync(Guid id, CancellationToken ct);

    /// <summary>Those of the payments that carriers collected and still owe.</summary>
    Task<IReadOnlyList<Payment>> GetOwedAsync(IReadOnlyCollection<Guid> paymentIds, CancellationToken ct);
    void Add(DeliverySettlement settlement);
}
