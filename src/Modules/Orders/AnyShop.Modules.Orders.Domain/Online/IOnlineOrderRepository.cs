namespace AnyShop.Modules.Orders.Domain.Online;

public interface IOnlineOrderRepository
{
    Task<OrderContact?> FindContactAsync(Guid orderId, CancellationToken ct);
    Task<Shipment?> FindShipmentAsync(Guid id, CancellationToken ct);

    /// <summary>Reads the shipment again, after the order was locked.</summary>
    Task ReloadAsync(Shipment shipment, CancellationToken ct);

    /// <summary>Orders of this phone number that are waiting for their money or goods.</summary>
    Task<int> CountOpenAsync(string phoneKey, CancellationToken ct);
    Task<IReadOnlyList<Guid>> GetExpiredIdsAsync(DateTimeOffset now, CancellationToken ct);
    void Add(OrderContact contact);
    void Add(Shipment shipment);
}
