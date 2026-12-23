using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Modules.Orders.Application.Online.GetDeliveryCash;
using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Payments.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Online;

/// <summary>Cash that carriers owe for orders of the locations where the current account works.</summary>
internal sealed class OwedCash(IReadDb db, IDeliveryCash cash, ICurrentAccess access)
{
    public async Task<IReadOnlyList<OwedDeliveryCash>> GetAsync(CancellationToken ct)
    {
        var payments = await cash.GetOwedAsync(ct);
        var (ids, locationIds) = (payments.Select(p => p.OrderId).ToList(), access.Get().LocationIds);
        var orders = await db.Query<Order>().Where(o => ids.Contains(o.Id) && (locationIds == null || locationIds.Contains(o.LocationId)))
            .Select(o => new { o.Id, o.Number, o.Currency }).ToDictionaryAsync(o => o.Id, ct);
        var shipments = (await db.Query<Shipment>().Where(s => ids.Contains(s.OrderId) && s.Status == ShipmentStatus.Delivered).ToListAsync(ct))
            .ToDictionary(s => s.OrderId);
        return [.. payments.Where(p => orders.ContainsKey(p.OrderId)).Select(p => new OwedDeliveryCash(p.Id, p.OrderId, orders[p.OrderId].Number,
            shipments[p.OrderId].Carrier, shipments[p.OrderId].TrackingCode, orders[p.OrderId].Currency, p.Amount, p.CreatedAt))];
    }
}
