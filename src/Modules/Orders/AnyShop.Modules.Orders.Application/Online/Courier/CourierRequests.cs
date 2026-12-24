using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Orders.Domain.Orders;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Online.Courier;

/// <summary>What the signed-in person has to bring to customers now. The address belongs to the work, so no other permission is needed.</summary>
[Requires(Permission.Deliver)]
public sealed record GetMyDeliveriesQuery : IQuery<IReadOnlyList<MyDelivery>>;

/// <param name="Door">Where the customer showed the door on the map.</param>
/// <param name="ToCollect">The cash that the customer has to pay.</param>
/// <param name="IsSharing">The customer can see the position now.</param>
public sealed record MyDelivery(
    Guid ShipmentId, string Number, string Status, string Name, string Phone, string? Address, string? Note, MapPoint? Door, string Currency, decimal ToCollect,
    DateTimeOffset SentAt, bool IsSharing, IReadOnlyList<string> Goods);

/// <summary>The trip to this customer begins. From now on, the customer can see where the goods are.</summary>
[Requires(Permission.Deliver)]
public sealed record StartTripCommand(Guid ShipmentId) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"shipment:{ShipmentId}";
}

/// <summary>Every few seconds during a trip.</summary>
[Requires(Permission.Deliver)]
public sealed record SharePositionCommand(Guid ShipmentId, double? Latitude, double? Longitude, double? Accuracy) : ICommand<Guid>;

[Requires(Permission.Deliver)]
public sealed record StopSharingCommand(Guid ShipmentId) : ICommand<Guid>;

internal sealed class GetMyDeliveriesQueryHandler(IReadDb db, Positions positions, ICurrentAccess access) : IQueryHandler<GetMyDeliveriesQuery, IReadOnlyList<MyDelivery>>
{
    public async Task<Result<IReadOnlyList<MyDelivery>>> HandleAsync(GetMyDeliveriesQuery query, CancellationToken ct)
    {
        var me = access.Get().Actor.Id;
        var found = await db.Query<Shipment>().Where(s => s.CourierId == me && s.ClosedAt == null).OrderBy(s => s.SentAt).Take(100)
            .Join(db.Query<Order>().Include(o => o.Lines), s => s.OrderId, o => o.Id, (shipment, order) => new { Shipment = shipment, Order = order })
            .Join(db.Query<OrderContact>(), x => x.Order.Id, c => c.OrderId, (x, contact) => new { x.Shipment, x.Order, Lines = x.Order.Lines.ToList(), Contact = contact }).ToListAsync(ct);
        var deliveries = new List<MyDelivery>();
        foreach (var x in found)
        {
            deliveries.Add(new MyDelivery(x.Shipment.Id, x.Order.Number, x.Shipment.Status.ToString(), x.Contact.Name, x.Contact.Phone, x.Contact.Address, x.Contact.Note,
                x.Contact.Latitude is { } latitude ? new MapPoint(latitude, x.Contact.Longitude!.Value) : null, x.Order.Currency, x.Shipment.ToCollect, x.Shipment.SentAt,
                await positions.FindAsync(x.Shipment.Id, ct) is not null,
                [.. x.Lines.OrderBy(l => l.Position).Select(l => $"{Common.Domain.DecimalText.Format(l.Quantity)} × {string.Join(", ", new[] { l.ProductName, l.Options }.Where(t => t.Length > 0))}")]));
        }

        return deliveries;
    }
}

/// <summary>The own deliveries only, and only while the goods are on their way.</summary>
internal sealed class OwnDeliveries(IReadDb db, ICurrentAccess access)
{
    public Task<bool> IsOnTheWayAsync(Guid shipmentId, CancellationToken ct)
    {
        var me = access.Get().Actor.Id;
        return db.Query<Shipment>().AnyAsync(s => s.Id == shipmentId && s.CourierId == me && s.Status == ShipmentStatus.OnTheWay, ct);
    }
}

internal sealed class StartTripCommandHandler(OnlineDesk desk, IOnlineOrderRepository online, Positions positions, ICurrentAccess access, TimeProvider clock) : ICommandHandler<StartTripCommand, Guid>
{
    /// <summary>A trip that is started again after a break is the same trip for the customer.</summary>
    private static readonly TimeSpan SameTrip = TimeSpan.FromHours(3);

    public async Task<Result<Guid>> HandleAsync(StartTripCommand command, CancellationToken ct)
    {
        var locked = await desk.LockShipmentAsync(command.ShipmentId, ct, alsoCourier: true);
        if (!locked.IsSuccess)
        {
            return locked.Error;
        }

        var ((order, shipment), actor, now) = (locked.Value, access.Get().Actor, clock.GetUtcNow());
        if (shipment.CourierId != actor.Id)
        {
            return OnlineOrderErrors.ShipmentNotFound;
        }

        if (shipment.Status != ShipmentStatus.OnTheWay)
        {
            return OnlineOrderErrors.NotOnTheWay;
        }

        if (!(await online.GetStepsAsync(order.Id, ct)).Any(s => s.Kind == DeliveryStepKind.OutForDelivery && s.At > now - SameTrip))
        {
            online.Add(DeliveryStep.Create(Guid.CreateVersion7(), order.Id, DeliveryStepKind.OutForDelivery, null, null, actor, now));
        }

        await positions.StartAsync(shipment.Id, ct);
        return shipment.Id;
    }
}

internal sealed class SharePositionCommandHandler(OwnDeliveries own, Positions positions, TimeProvider clock) : ICommandHandler<SharePositionCommand, Guid>
{
    private static readonly Error NoTrip = Error.Conflict("no_trip", "This trip has ended, so nobody sees where you are. Start it again.");

    public async Task<Result<Guid>> HandleAsync(SharePositionCommand command, CancellationToken ct)
    {
        if (!Door.IsOnEarth(command.Latitude, command.Longitude))
        {
            return Door.NoPlace;
        }

        if (!await own.IsOnTheWayAsync(command.ShipmentId, ct))
        {
            return OnlineOrderErrors.NotOnTheWay;
        }

        if (!await positions.IsTripAsync(command.ShipmentId, ct))
        {
            return NoTrip;
        }

        await positions.ShareAsync(command.ShipmentId, new Position(command.Latitude!.Value, command.Longitude!.Value,
            command.Accuracy is >= 0 and < 100_000 ? command.Accuracy : null, clock.GetUtcNow()), ct);
        // The trip may have ended at the same moment. Then nothing of it may stay.
        if (!await positions.IsTripAsync(command.ShipmentId, ct) || !await own.IsOnTheWayAsync(command.ShipmentId, ct))
        {
            await positions.ClearAsync(command.ShipmentId, ct);
        }

        return command.ShipmentId;
    }
}

internal sealed class StopSharingCommandHandler(IReadDb db, Positions positions, ICurrentAccess access) : ICommandHandler<StopSharingCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(StopSharingCommand command, CancellationToken ct)
    {
        var me = access.Get().Actor.Id;
        if (!await db.Query<Shipment>().AnyAsync(s => s.Id == command.ShipmentId && s.CourierId == me, ct))
        {
            return OnlineOrderErrors.ShipmentNotFound;
        }

        await positions.ClearAsync(command.ShipmentId, ct);
        return command.ShipmentId;
    }
}
