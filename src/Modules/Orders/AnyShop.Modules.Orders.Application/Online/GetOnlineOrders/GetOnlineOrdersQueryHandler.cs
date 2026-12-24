using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Payments.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Online.GetOnlineOrders;

internal sealed class GetOnlineOrdersQueryHandler(IReadDb db, ITransferRefunds refunds, IGatewayPayments gateway, IInventory inventory, DeliveryDates dates, ICurrentAccess currentAccess)
    : IQueryHandler<GetOnlineOrdersQuery, IReadOnlyList<OnlineOrderSummary>>
{
    private const int PageSize = 100;

    public async Task<Result<IReadOnlyList<OnlineOrderSummary>>> HandleAsync(GetOnlineOrdersQuery query, CancellationToken ct)
    {
        var access = currentAccess.Get();
        var (locationIds, seesContacts) = (access.LocationIds, access.Has(Permission.ViewContacts));
        var waiting = (await refunds.GetAsync(orderId: null, ct)).Select(r => r.OrderId).ToHashSet();
        var held = (await gateway.GetHeldOrdersAsync(ct)).ToHashSet();
        var orders = db.Query<Order>()
            .Where(o => o.Channel == OrderChannel.Online && (locationIds == null || locationIds.Contains(o.LocationId)));
        if (query.OpenOnly)
        {
            orders = orders.Where(o => o.Status == OrderStatus.Confirmed || o.Owed > 0 || waiting.Contains(o.Id) || held.Contains(o.Id));
        }

        if (query.Before is { } lastId)
        {
            var lastTime = await db.Query<Order>().Where(o => o.Id == lastId).Select(o => (DateTimeOffset?)o.CreatedAt).SingleOrDefaultAsync(ct);
            orders = orders.Where(o => o.CreatedAt < lastTime || (o.CreatedAt == lastTime && o.Id.CompareTo(lastId) < 0));
        }

        var page = await orders.OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.Id).Take(PageSize)
            .Join(db.Query<OrderContact>(), o => o.Id, c => c.OrderId, (o, c) => new
            {
                Order = o, c.Name, c.Phone,
                Shipment = db.Query<Shipment>().Where(s => s.OrderId == o.Id).OrderByDescending(s => s.SentAt).Select(s => (ShipmentStatus?)s.Status).FirstOrDefault(),
            })
            .OrderByDescending(x => x.Order.CreatedAt).ThenByDescending(x => x.Order.Id).ToListAsync(ct);
        var onItsWay = await gateway.GetWaitingRefundsAsync(page.ConvertAll(x => x.Order.Id), ct);
        var missing = await inventory.GetOrdersWithMissingGoodsAsync(page.ConvertAll(x => x.Order.Id), ct);
        var today = await dates.GetTodayAsync(ct);
        return page.ConvertAll(x => new OnlineOrderSummary(x.Order.Id, x.Order.Number, x.Order.Status.ToString(), x.Order.PaymentStatus.ToString(),
            x.Order.FulfillmentStatus.ToString(), x.Order.IsOnTheWay, x.Order.Delivery!.Value.ToString(), x.Order.PaymentChoice!.Value.ToString(), x.Name,
            seesContacts ? x.Phone : Mask.Phone(x.Phone), x.Order.Currency, x.Order.Total, x.Order.CreatedAt, x.Order.PayBefore,
            waiting.Contains(x.Order.Id), x.Order.ConfirmBefore, x.Order.Owed, x.Shipment?.ToString(),
            onItsWay.GetValueOrDefault(x.Order.Id), held.Contains(x.Order.Id), missing.Contains(x.Order.Id),
            IsOpen(x.Order) && x.Order.ArriveUntil < today, IsOpen(x.Order) ? x.Order.ArriveUntil : null));
    }

    /// <summary>The customer still waits for the goods, and nothing else holds the order up.</summary>
    private static bool IsOpen(Order order) => order is { Status: OrderStatus.Confirmed, PayBefore: null } && (order.FulfillmentStatus == FulfillmentStatus.Unfulfilled || order.IsOnTheWay);
}
