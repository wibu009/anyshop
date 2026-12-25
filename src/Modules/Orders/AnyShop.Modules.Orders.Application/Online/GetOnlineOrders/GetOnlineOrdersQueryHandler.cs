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
            orders = orders.Where(o => o.Status == OrderStatus.Confirmed || o.Owed > 0 || waiting.Contains(o.Id) || held.Contains(o.Id) || db.Query<CarrierBooking>().Any(b => b.OrderId == o.Id && b.NeedsLook));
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
        var (today, ids) = (await dates.GetTodayAsync(ct), page.ConvertAll(x => x.Order.Id));
        var steps = (await db.Query<DeliveryStep>().Where(s => ids.Contains(s.OrderId)).ToListAsync(ct)).ToLookup(s => s.OrderId);
        var troubled = (await db.Query<CarrierBooking>().Where(b => ids.Contains(b.OrderId) && (b.NeedsLook || (b.ClosedAt == null && b.Problem != null))).Select(b => b.OrderId).ToListAsync(ct)).ToHashSet();
        var back = (await db.Query<CarrierBooking>().Where(b => ids.Contains(b.OrderId) && b.Stage == CarrierStage.CameBack).Select(b => b.OrderId).ToListAsync(ct)).ToHashSet();
        return page.ConvertAll(x => (x.Order, x.Name, x.Phone, x.Shipment, Expected: Expectation.Of(x.Order, steps[x.Order.Id], today))).ConvertAll(x => new OnlineOrderSummary(x.Order.Id, x.Order.Number, x.Order.Status.ToString(), x.Order.PaymentStatus.ToString(),
            x.Order.FulfillmentStatus.ToString(), x.Order.IsOnTheWay, x.Order.Delivery!.Value.ToString(), x.Order.PaymentChoice!.Value.ToString(), x.Name,
            seesContacts ? x.Phone : Mask.Phone(x.Phone), x.Order.Currency, x.Order.Total, x.Order.CreatedAt, x.Order.PayBefore,
            waiting.Contains(x.Order.Id), x.Order.ConfirmBefore, x.Order.Owed, x.Shipment?.ToString(),
            onItsWay.GetValueOrDefault(x.Order.Id), held.Contains(x.Order.Id), missing.Contains(x.Order.Id),
            x.Expected.IsLate, x.Expected.Days?.Until, x.Expected.IsReady, x.Order.IsWaitingForMoney, x.Order.IsBooked, x.Order.IsOnTheWay && back.Contains(x.Order.Id), troubled.Contains(x.Order.Id), x.Order.Source!.Value.ToString(), x.Order.WaitsFor));
    }
}
