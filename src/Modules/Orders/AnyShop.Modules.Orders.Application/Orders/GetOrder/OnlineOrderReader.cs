using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Orders.Application.Online;
using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Payments.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Orders.GetOrder;

internal sealed class OnlineOrderReader(
    IReadDb db, IPayments payments, ITransferRefunds refunds, IGatewayPayments gateway, IActorNames actorNames, ICurrentAccess currentAccess)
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
        var requests = await refunds.GetAsync(order.Id, ct);
        var online = await gateway.GetAsync(order.Id, ct);
        var names = await actorNames.LoadAsync(
            [.. shipments.Select(s => s.Actor), .. requests.Select(r => r.RequestedBy), .. requests.Select(r => r.DecidedBy).OfType<Actor>(), .. online.Refunds.Select(r => r.RequestedBy)], ct);
        var access = currentAccess.Get();
        var isMasked = !access.Has(Permission.ViewContacts);
        // Whoever approves a refund must see where the money goes.
        var seesAccounts = !isMasked || access.Has(Permission.ConfirmPayments) || access.Has(Permission.ApproveRefunds);
        // People write phone numbers and door codes into it, but whoever packs the order needs it.
        var note = !isMasked || access.Has(Permission.ManageOnlineOrders) ? contact.Note : null;
        var paid = (await payments.GetBalanceAsync(order.Id, ct)).Paid;
        return new OnlineOrderResponse(order.Delivery!.Value.ToString(), order.PaymentChoice!.Value.ToString(), order.DeliveryFee, order.PayBefore,
            order.ConfirmBefore, order.IsOnTheWay, order.Status == OrderStatus.Cancelled ? 0 : Math.Max(0, order.Total - paid), order.Owed, order.CancelledAt,
            order.CancelReason,
            isMasked
                ? new ContactResponse(contact.Name, Mask.Phone(contact.Phone), null, null, note, true, contact.RemovedAt is not null)
                : new ContactResponse(contact.Name, contact.Phone, contact.Email, contact.Address, contact.Note, false, contact.RemovedAt is not null),
            shipments.ConvertAll(s => new ShipmentResponse(
                s.Id, s.Carrier, s.TrackingCode, s.ToCollect, s.Status.ToString(), s.FailureReason, s.SentAt, s.ClosedAt, names[s.Actor])),
            [.. requests.Select(r => new RefundRequestResponse(r.Id, r.Amount, seesAccounts ? r.Destination : null, r.Status, r.RequestedAt,
                names[r.RequestedBy], r.DecidedAt, r.DecidedBy is null ? null : names[r.DecidedBy]))],
            online.Payments, [.. online.Refunds.Select(r => new GatewayRefundResponse(r.Id, r.PaymentId, r.Amount, r.Status, r.NeedsPerson, r.Detail, r.RequestedAt, names[r.RequestedBy]))]);
    }
}
