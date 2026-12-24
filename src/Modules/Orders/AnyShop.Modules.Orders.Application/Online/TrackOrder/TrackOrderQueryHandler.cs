using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Payments.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Orders.Application.Online.TrackOrder;

internal sealed class TrackOrderQueryHandler(IReadDb db, IPayments payments, IGatewayPayments gateway, IPayoutAccount payout) : IQueryHandler<TrackOrderQuery, TrackedOrderResponse>
{
    public async Task<Result<TrackedOrderResponse>> HandleAsync(TrackOrderQuery query, CancellationToken ct)
    {
        var hash = TrackingToken.IsValid(query.Token) ? TrackingToken.Hash(query.Token!) : null;
        if (hash is null || await db.Query<Order>().Include(o => o.Lines).SingleOrDefaultAsync(o => o.TrackingHash == hash || o.FoundTrackingHash == hash, ct) is not { } order)
        {
            return WebShopErrors.TrackingNotFound;
        }

        // The number of a piece that is still in the shop is nobody's business yet.
        var hasGoods = order.FulfillmentStatus == FulfillmentStatus.Fulfilled && !order.IsOnTheWay;
        var contact = await db.Query<OrderContact>().SingleAsync(c => c.OrderId == order.Id, ct);
        var shipment = await db.Query<Shipment>().Where(s => s.OrderId == order.Id).OrderByDescending(s => s.SentAt).FirstOrDefaultAsync(ct);
        var balance = await payments.GetBalanceAsync(order.Id, ct);
        var due = order.Status == OrderStatus.Confirmed ? Math.Max(0, order.Total - balance.Paid) : 0;
        var account = due > 0 && order.PaymentChoice == PaymentChoice.BankTransfer ? await payout.GetAsync(ct) : null;
        return new TrackedOrderResponse(order.Number, StageOf(order, shipment), order.Delivery!.Value.ToString(), order.PaymentChoice!.Value.ToString(),
            order.Currency, order.Total - order.DeliveryFee, order.DeliveryFee, order.Total, balance.Paid, balance.Refunded, due, order.CreatedAt,
            order.Status == OrderStatus.Confirmed ? order.PayBefore : null, order.ReturnableUntil, order.CancelReason, order.TrackingHash == hash && CanCancel(order, balance.Paid),
            contact.Name, Mask.Phone(contact.Phone),
            account is null ? null : new TransferInstructions(account.BankName, account.AccountNumber, account.Holder, due, Message(order),
                VietQr.Create(account.BankCode, account.AccountNumber, due, order.Currency, Message(order))),
            shipment is null ? null : new TrackedShipment(shipment.Carrier, shipment.TrackingCode, shipment.SentAt),
            [.. order.Lines.OrderBy(l => l.Position).Select(l => new TrackedLine(l.ProductName, l.Options, hasGoods ? l.Serial : null, l.Quantity, l.UnitPrice, l.LineTotal))],
            due > 0 && order.PaymentChoice == PaymentChoice.Online ? await GetOnlineStateAsync(order.Id, ct) : null);
    }

    private async Task<OnlinePaymentState> GetOnlineStateAsync(Guid orderId, CancellationToken ct)
    {
        var last = (await gateway.GetAsync(orderId, ct)).Payments.LastOrDefault();
        return new OnlinePaymentState(await gateway.FindNameAsync(ct), last?.Status == "Open", last?.Status == "Failed" ? last.Detail ?? "The payment did not work." : null);
    }

    /// <summary>A customer can stop an order that nobody paid or packed yet. Everything else needs the shop.</summary>
    internal static bool CanCancel(Order order, decimal paid) =>
        order.Status == OrderStatus.Confirmed && order.FulfillmentStatus == FulfillmentStatus.Unfulfilled && paid == 0;

    /// <summary>Banks often drop punctuation, so there is none.</summary>
    private static string Message(Order order) => order.Number.Replace("-", "");

    private static string StageOf(Order order, Shipment? shipment) =>
        order.Status == OrderStatus.Cancelled ? "Cancelled"
        : shipment?.Status == ShipmentStatus.Failed ? "DeliveryFailed"
        : order.IsOnTheWay ? "OnTheWay"
        : order.FulfillmentStatus == FulfillmentStatus.Fulfilled ? "Done"
        : order.PayBefore is not null ? "WaitingForPayment"
        : "Preparing";
}
