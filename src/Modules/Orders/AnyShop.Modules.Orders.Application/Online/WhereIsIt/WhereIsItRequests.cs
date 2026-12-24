using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Orders.Application.Online.TrackOrder;
using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Orders.Domain.Orders;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Online.WhereIsIt;

/// <summary>The map of a delivery for the customer, who asks again every few seconds during a trip.</summary>
/// <param name="Token">The secret from the customer's link.</param>
[Public]
public sealed record WhereIsItQuery(string? Token) : IQuery<DeliveryMap>;

/// <summary>The settings of a map, for whoever delivers and for whoever shows a location on it.</summary>
[Requires(Permission.Deliver, Permission.ManageOnlineOrders, Permission.PublishConfiguration)]
public sealed record GetMapQuery : IQuery<MapSettings>;

/// <param name="Tiles">Where the pictures of the map come from. Empty for a map without pictures.</param>
public sealed record MapSettings(string Tiles);

/// <summary>The same for the shop.</summary>
[Requires(Permission.ManageOnlineOrders)]
public sealed record WhereIsOrderQuery(Guid OrderId) : IQuery<DeliveryMap>;

/// <param name="Shop">Where the goods come from, if the shop marked it.</param>
/// <param name="Door">Where they go, if the customer showed it.</param>
/// <param name="Position">Where they are now, if somebody of the shop brings them and shares it.</param>
/// <param name="Tiles">Where the pictures of the map come from.</param>
/// <param name="CanShowDoor">The customer can still set or move the door.</param>
public sealed record DeliveryMap(MapPoint? Shop, MapPoint? Door, Position? Position, string Tiles, bool CanShowDoor);

/// <summary>The customer shows the door on the map, so the person who delivers finds it.</summary>
[Public]
public sealed record ShowDoorCommand(string? Token, double? Latitude, double? Longitude) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"door:{Online.TrackingToken.Hash(Token ?? "")}";
}

internal sealed class GetMapQueryHandler(ISettings settings) : IQueryHandler<GetMapQuery, MapSettings>
{
    public async Task<Result<MapSettings>> HandleAsync(GetMapQuery query, CancellationToken ct) => new MapSettings(await settings.GetAsync(WebShop.MapTiles, ct));
}

internal sealed class DeliveryMaps(IReadDb db, IInventory inventory, Positions positions, ISettings settings)
{
    public async Task<DeliveryMap> GetAsync(Order order, bool showsDoor, CancellationToken ct)
    {
        var contact = await db.Query<OrderContact>().SingleAsync(c => c.OrderId == order.Id, ct);
        var shipment = await db.Query<Shipment>().Where(s => s.OrderId == order.Id && s.CourierId != null && s.Status == ShipmentStatus.OnTheWay)
            .Select(s => (Guid?)s.Id).FirstOrDefaultAsync(ct);
        return new DeliveryMap((await inventory.GetPlaceAsync(order.LocationId, ct)).Point,
            showsDoor && contact.Latitude is { } latitude ? new MapPoint(latitude, contact.Longitude!.Value) : null,
            shipment is { } id ? await positions.FindAsync(id, ct) : null, await settings.GetAsync(WebShop.MapTiles, ct), CanShowDoor(order));
    }

    public static bool CanShowDoor(Order order) => order is { Status: OrderStatus.Confirmed, Delivery: DeliveryMethod.Delivery };
}

internal sealed class WhereIsItQueryHandler(IReadDb db, DeliveryMaps maps) : IQueryHandler<WhereIsItQuery, DeliveryMap>
{
    public async Task<Result<DeliveryMap>> HandleAsync(WhereIsItQuery query, CancellationToken ct) =>
        await TrackOrderQueryHandler.FindAsync(db, query.Token, ct) is not { } order ? WebShopErrors.TrackingNotFound
        // The door is the address, and somebody who comes nearer shows it as well. The link that finding an order makes shows neither.
        : TrackOrderQueryHandler.IsOwn(order, query.Token) ? await maps.GetAsync(order, showsDoor: true, ct)
        : new DeliveryMap(null, null, null, "", CanShowDoor: false);
}

internal sealed class WhereIsOrderQueryHandler(IReadDb db, DeliveryMaps maps, ICurrentAccess currentAccess) : IQueryHandler<WhereIsOrderQuery, DeliveryMap>
{
    public async Task<Result<DeliveryMap>> HandleAsync(WhereIsOrderQuery query, CancellationToken ct)
    {
        var access = currentAccess.Get();
        return await db.Query<Order>().SingleOrDefaultAsync(o => o.Id == query.OrderId, ct) is not { Channel: OrderChannel.Online } order || !access.CanUse(order.LocationId)
            ? OrderErrors.NotFound
            // The door says as much as the address (rule 10.7).
            : await maps.GetAsync(order, access.Has(Permission.ViewContacts), ct);
    }
}

internal sealed class ShowDoorCommandHandler(IReadDb db, IOrderRepository orders, IOnlineOrderRepository online) : ICommandHandler<ShowDoorCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(ShowDoorCommand command, CancellationToken ct)
    {
        if (!Door.IsOnEarth(command.Latitude, command.Longitude))
        {
            return Door.NoPlace;
        }

        if (await TrackOrderQueryHandler.FindAsync(db, command.Token, ct) is not { } found || !TrackOrderQueryHandler.IsOwn(found, command.Token) || await orders.LockAsync(found.Id, ct) is not { } order)
        {
            return WebShopErrors.TrackingNotFound;
        }

        if (!DeliveryMaps.CanShowDoor(order))
        {
            return OnlineOrderErrors.Closed;
        }

        (await online.FindContactAsync(order.Id, ct))!.ShowDoor(command.Latitude!.Value, command.Longitude!.Value);
        return order.Id;
    }
}
