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

    public void Add(OrderContact contact) => db.Add(contact);

    public void Add(Shipment shipment) => db.Add(shipment);
}
