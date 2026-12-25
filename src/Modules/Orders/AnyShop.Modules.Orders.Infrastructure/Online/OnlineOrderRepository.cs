using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Orders.Domain.Orders;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Infrastructure.Online;

internal sealed class OnlineOrderRepository(AnyShopDbContext db) : IOnlineOrderRepository
{
    public Task<OrderContact?> FindContactAsync(Guid orderId, CancellationToken ct) =>
        db.Set<OrderContact>().SingleOrDefaultAsync(c => c.OrderId == orderId, ct);

    public Task<Shipment?> FindShipmentAsync(Guid id, CancellationToken ct) => db.Set<Shipment>().SingleOrDefaultAsync(s => s.Id == id, ct);

    public Task ReloadAsync(Shipment shipment, CancellationToken ct) => db.Entry(shipment).ReloadAsync(ct);

    public Task<int> CountOpenAsync(string phoneKey, CancellationToken ct) =>
        db.Set<Order>().CountAsync(o => o.Status == OrderStatus.Confirmed
            && db.Set<OrderContact>().Any(c => c.OrderId == o.Id && c.PhoneKey == phoneKey), ct);

    public async Task<IReadOnlyList<Guid>> GetExpiredIdsAsync(DateTimeOffset now, CancellationToken ct) =>
        await db.Set<Order>().Where(o => o.Status == OrderStatus.Confirmed && (o.PayBefore < now || o.ConfirmBefore < now)).OrderBy(o => o.CreatedAt)
            .Select(o => o.Id).Take(100).ToListAsync(ct);

    public async Task<IReadOnlyList<Shipment>> GetShipmentsAsync(Guid orderId, CancellationToken ct) =>
        await db.Set<Shipment>().Where(s => s.OrderId == orderId).ToListAsync(ct);

    public Task<DeliveryStep?> FindStepAsync(Guid id, CancellationToken ct) => db.Set<DeliveryStep>().SingleOrDefaultAsync(s => s.Id == id, ct);

    public async Task<IReadOnlyList<DeliveryStep>> GetStepsAsync(Guid orderId, CancellationToken ct) =>
        await db.Set<DeliveryStep>().Where(s => s.OrderId == orderId).ToListAsync(ct);

    public Task<CarrierLink?> FindCarrierAsync(Guid id, CancellationToken ct) => db.Set<CarrierLink>().SingleOrDefaultAsync(c => c.Id == id && c.RemovedAt == null, ct);

    public Task<Shipment?> FindShipmentAsync(string carrier, string trackingCode, CancellationToken ct) =>
        db.Set<Shipment>().Where(s => s.Carrier.ToLower() == carrier.ToLower() && s.TrackingCode == trackingCode).OrderByDescending(s => s.SentAt).FirstOrDefaultAsync(ct);

    public Task<CustomerMessage?> FindMessageAsync(Guid id, CancellationToken ct) => db.Set<CustomerMessage>().SingleOrDefaultAsync(m => m.Id == id, ct);

    public Task<CarrierBooking?> FindBookingAsync(Guid id, CancellationToken ct) => db.Set<CarrierBooking>().SingleOrDefaultAsync(b => b.Id == id, ct);

    public Task<CarrierBooking?> FindBookingAsync(Guid carrierId, string trackingCode, CancellationToken ct) =>
        db.Set<CarrierBooking>().Where(b => b.CarrierId == carrierId && b.TrackingCode == trackingCode).OrderByDescending(b => b.CreatedAt).FirstOrDefaultAsync(ct);

    public Task ReloadAsync(CarrierBooking booking, CancellationToken ct) => db.Entry(booking).ReloadAsync(ct);

    public async Task<IReadOnlyList<CarrierBooking>> GetBookingsAsync(Guid orderId, CancellationToken ct) =>
        await db.Set<CarrierBooking>().Where(b => b.OrderId == orderId).ToListAsync(ct);

    public void Add(CarrierBooking booking) => db.Add(booking);

    public void Add(DeliveryStep step) => db.Add(step);

    public void Add(CarrierLink link) => db.Add(link);

    public void Add(OrderContact contact) => db.Add(contact);

    public void Add(Shipment shipment) => db.Add(shipment);
}
