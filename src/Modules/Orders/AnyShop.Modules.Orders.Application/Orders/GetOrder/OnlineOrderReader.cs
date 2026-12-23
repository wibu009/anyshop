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
    IReadDb db, IPayments payments, OrderDebt debt, ITransferRefunds refunds, IActorNames actorNames, ICurrentAccess currentAccess)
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
        var names = await actorNames.LoadAsync(
            [.. shipments.Select(s => s.Actor), .. requests.Select(r => r.RequestedBy), .. requests.Select(r => r.DecidedBy).OfType<Actor>()], ct);
        var isMasked = !currentAccess.Get().Has(Permission.ViewContacts);
        var paid = (await payments.GetBalanceAsync(order.Id, ct)).Paid;
        return new OnlineOrderResponse(order.Delivery!.Value.ToString(), order.PaymentChoice!.Value.ToString(), order.DeliveryFee, order.PayBefore,
            order.IsOnTheWay, order.Status == OrderStatus.Cancelled ? 0 : Math.Max(0, order.Total - paid), await debt.GetAsync(order, ct), order.CancelledAt,
            order.CancelReason,
            isMasked
                ? new ContactResponse(contact.Name, Mask.Phone(contact.Phone), null, null, contact.Note, true, contact.RemovedAt is not null)
                : new ContactResponse(contact.Name, contact.Phone, contact.Email, contact.Address, contact.Note, false, contact.RemovedAt is not null),
            shipments.ConvertAll(s => new ShipmentResponse(
                s.Id, s.Carrier, s.TrackingCode, s.Status.ToString(), s.FailureReason, s.SentAt, s.ClosedAt, names[s.Actor])),
            [.. requests.Select(r => new RefundRequestResponse(r.Id, r.Amount, isMasked ? "" : r.Destination, r.Status, r.RequestedAt,
                names[r.RequestedBy], r.DecidedAt, r.DecidedBy is null ? null : names[r.DecidedBy]))]);
    }
}
