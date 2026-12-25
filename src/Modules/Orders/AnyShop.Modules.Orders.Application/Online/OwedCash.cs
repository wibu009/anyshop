using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Orders.Application.Online.GetDeliveryCash;
using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Payments.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Online;

/// <summary>Cash that carriers owe for orders of the locations where the current account works.</summary>
internal sealed class OwedCash(IReadDb db, IDeliveryCash cash, IActorNames actorNames, ICurrentAccess access)
{
    public async Task<IReadOnlyList<OwedDeliveryCash>> GetAsync(CancellationToken ct)
    {
        var payments = await cash.GetOwedAsync(ct);
        var (ids, locationIds) = (payments.Select(p => p.OrderId).ToList(), access.Get().LocationIds);
        var orders = await db.Query<Order>().Where(o => ids.Contains(o.Id) && (locationIds == null || locationIds.Contains(o.LocationId)))
            .Select(o => new { o.Id, o.Number, o.Currency, o.LocationId }).ToDictionaryAsync(o => o.Id, ct);
        var shipments = (await db.Query<Shipment>().Where(s => ids.Contains(s.OrderId) && s.Status == ShipmentStatus.Delivered).ToListAsync(ct))
            .ToDictionary(s => s.OrderId);
        var shipmentIds = shipments.Values.Select(s => s.Id).ToList();
        var bookings = await db.Query<CarrierBooking>().Where(b => b.ShipmentId != null && shipmentIds.Contains(b.ShipmentId.Value)).ToDictionaryAsync(b => b.ShipmentId!.Value, ct);
        var names = await actorNames.LoadAsync(shipments.Values.Select(s => s.CourierId).OfType<Guid>().Select(Person), ct);
        return [.. payments.Where(p => orders.ContainsKey(p.OrderId)).Select(p => new OwedDeliveryCash(p.Id, p.OrderId, orders[p.OrderId].Number,
            shipments[p.OrderId].Carrier, shipments[p.OrderId].TrackingCode, orders[p.OrderId].Currency, p.Amount, p.CreatedAt, orders[p.OrderId].LocationId,
            shipments[p.OrderId].CourierId is { } courier ? names[Person(courier)] : null,
            bookings.GetValueOrDefault(shipments[p.OrderId].Id)?.PaidOutAt, bookings.GetValueOrDefault(shipments[p.OrderId].Id)?.Fee))];

        static Actor Person(Guid id) => new(ActorType.Human, id, OnBehalfOfId: null);
    }
}
