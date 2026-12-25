namespace AnyShop.Modules.Orders.Domain.Online;

public interface IOnlineOrderRepository
{
    Task<OrderContact?> FindContactAsync(Guid orderId, CancellationToken ct);
    Task<Shipment?> FindShipmentAsync(Guid id, CancellationToken ct);

    /// <summary>Reads the shipment again, after the order was locked.</summary>
    Task ReloadAsync(Shipment shipment, CancellationToken ct);

    /// <summary>Orders of this phone number that are waiting for their money or goods.</summary>
    Task<int> CountOpenAsync(string phoneKey, CancellationToken ct);

    /// <summary>Orders that nobody paid, or that nobody in the shop kept, in time.</summary>
    Task<IReadOnlyList<Guid>> GetExpiredIdsAsync(DateTimeOffset now, CancellationToken ct);
    Task<IReadOnlyList<Shipment>> GetShipmentsAsync(Guid orderId, CancellationToken ct);
    Task<DeliveryStep?> FindStepAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<DeliveryStep>> GetStepsAsync(Guid orderId, CancellationToken ct);

    /// <summary>One that is still connected.</summary>
    Task<CarrierLink?> FindCarrierAsync(Guid id, CancellationToken ct);

    /// <summary>The newest shipment that this carrier knows by the code. People do not always write its name with the same capital letters.</summary>
    Task<Shipment?> FindShipmentAsync(string carrier, string trackingCode, CancellationToken ct);
    Task<CarrierBooking?> FindBookingAsync(Guid id, CancellationToken ct);

    /// <summary>The one that a message of the carrier is about.</summary>
    Task<CarrierBooking?> FindBookingAsync(Guid carrierId, string trackingCode, CancellationToken ct);

    /// <summary>Reads the booking again, after the order was locked.</summary>
    Task ReloadAsync(CarrierBooking booking, CancellationToken ct);
    Task<IReadOnlyList<CarrierBooking>> GetBookingsAsync(Guid orderId, CancellationToken ct);
    void Add(CarrierBooking booking);
    Task<CustomerMessage?> FindMessageAsync(Guid id, CancellationToken ct);

    void Add(DeliveryStep step);
    void Add(CarrierLink link);
    void Add(OrderContact contact);
    void Add(Shipment shipment);
}
