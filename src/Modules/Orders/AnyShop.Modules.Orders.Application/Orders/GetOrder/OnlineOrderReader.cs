using AnyShop.Modules.Orders.Domain.Marketplaces;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Orders.Application.Online;
using AnyShop.Modules.Orders.Application.Online.Carriers;
using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Payments.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Orders.GetOrder;

internal sealed class OnlineOrderReader(
    IReadDb db, IInventory inventory, IPayments payments, IGatewayPayments gateway, DeliveryDates dates, IActorNames actorNames, ICurrentAccess currentAccess)
{
    /// <returns>Null for a counter sale.</returns>
    public async Task<OnlineOrderResponse?> ReadAsync(Order order, CancellationToken ct)
    {
        if (order.Channel != OrderChannel.Online)
        {
            return null;
        }

        var contact = await db.Query<OrderContact>().SingleAsync(c => c.OrderId == order.Id, ct);
        var shipments = await db.Query<Shipment>().Where(s => s.OrderId == order.Id).OrderBy(s => s.SentAt).ToListAsync(ct);
        var bookings = await db.Query<CarrierBooking>().Where(b => b.OrderId == order.Id).OrderBy(b => b.CreatedAt)
            .Join(db.Query<CarrierLink>(), b => b.CarrierId, c => c.Id, (b, c) => new { Booking = b, Link = c }).ToListAsync(ct);
        var online = await gateway.GetAsync(order.Id, ct);
        var names = await actorNames.LoadAsync(
            [.. shipments.Select(s => s.Actor), .. bookings.Select(b => b.Booking.Actor), .. shipments.Select(s => s.CourierId).OfType<Guid>().Select(id => new Actor(ActorType.Human, id, OnBehalfOfId: null)), .. online.Refunds.Select(r => r.RequestedBy)], ct);
        var access = currentAccess.Get();
        var isMasked = !access.Has(Permission.ViewContacts);
        // People write phone numbers and door codes into it, but whoever packs the order needs it.
        var note = !isMasked || access.Has(Permission.ManageOnlineOrders) ? contact.Note : null;
        var paid = (await payments.GetBalanceAsync(order.Id, ct)).Paid;
        var due = order.Status == OrderStatus.Cancelled ? 0 : Math.Max(0, order.Total - paid);
        var missesGoods = (await inventory.GetOrdersWithMissingGoodsAsync([order.Id], ct)).Count > 0;
        var steps = await db.Query<DeliveryStep>().Where(s => s.OrderId == order.Id).ToListAsync(ct);
        var expected = Expectation.Of(order, steps, await dates.GetTodayAsync(ct));
        return new OnlineOrderResponse(order.Delivery!.Value.ToString(), order.PaymentChoice!.Value.ToString(), order.DeliveryFee, order.PayBefore,
            order.ConfirmBefore, order.IsOnTheWay, due, order.CancelledAt,
            order.CancelReason,
            isMasked
                ? new ContactResponse(contact.Name, Mask.Phone(contact.Phone), null, null, note, true, contact.RemovedAt is not null)
                : new ContactResponse(contact.Name, contact.Phone, contact.Email, contact.Address, contact.Note, false, contact.RemovedAt is not null),
            shipments.ConvertAll(s => new ShipmentResponse(
                s.Id, s.Carrier, s.TrackingCode, s.ToCollect, s.Status.ToString(), s.FailureReason, s.SentAt, s.ClosedAt, names[s.Actor],
                s.CourierId is { } courier ? names[new Actor(ActorType.Human, courier, OnBehalfOfId: null)] : null)),
            online.Payments, [.. online.Refunds.Select(r => new GatewayRefundResponse(r.Id, r.PaymentId, r.Amount, r.Status, r.NeedsPerson, r.Detail, r.RequestedAt, names[r.RequestedBy]))],
            expected.Days, expected.IsLate, Journey.Of(order, shipments, steps, (await payments.GetMoneyAsync(order.Id, ct)).Payments),
            bookings.ConvertAll(b => new BookingResponse(b.Booking.Id, b.Link.Name, b.Link.Environment != nameof(CarrierEnvironment.Live), b.Booking.Status.ToString(), b.Booking.Stage.ToString(), b.Booking.TrackingCode,
                b.Booking.ToCollect, b.Booking.Fee, b.Booking.Problem, b.Booking.NeedsLook, b.Booking.ShipmentId, b.Booking.PaidOutAt, b.Booking.CreatedAt, names[b.Booking.Actor])), order.IsBooked, order.Source!.Value.ToString(),
            await db.Query<CustomerMessage>().Where(m => m.OrderId == order.Id).OrderBy(m => m.CreatedAt).ThenBy(m => m.Id)
                .Select(m => new MessageResponse(m.Id, m.News.ToString(), m.Status.ToString(), m.Problem, m.CreatedAt, m.ClosedAt)).ToListAsync(ct), order.Deposit, order.IsDepositPaid, missesGoods ? order.WaitsFor : null, missesGoods, due > 0 ? Math.Max(0, due - (order.Total - order.InAdvance)) : 0,
            await db.Query<MarketplaceOrder>().Where(o => o.Id == order.Id).Join(db.Query<MarketplaceShop>(), o => o.ShopId, s => s.Id, (o, s) => new FollowedOrder(s.Name, o.Number, o.Status == MarketplaceOrderStatus.Taken && s.RemovedAt == null, o.Problem)).SingleOrDefaultAsync(ct));
    }
}
