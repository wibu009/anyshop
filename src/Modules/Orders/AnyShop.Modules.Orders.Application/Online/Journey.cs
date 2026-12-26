using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Payments.Contracts;

namespace AnyShop.Modules.Orders.Application.Online;

/// <param name="Kind">Ordered, Paid, DepositPaid, Packed, Sent, AtPlace, OutForDelivery, Delayed, Failed, TryAgain, Delivered, PickedUp, CameBack or Cancelled.</param>
/// <param name="Place">Who has the goods, or where they are.</param>
/// <param name="Note">Words for the customer.</param>
public sealed record JourneyStep(string Kind, string? Place, string? Note, DateTimeOffset At);

/// <summary>Everything that happened to an order so far, for the customer and for the shop.</summary>
internal static class Journey
{
    public static IReadOnlyList<JourneyStep> Of(Order order, IEnumerable<Shipment> shipments, IEnumerable<DeliveryStep> steps, IEnumerable<PaymentInfo> payments)
    {
        var all = new List<JourneyStep> { new("Ordered", null, null, order.CreatedAt) };
        // Cash on delivery is paid when the goods arrive, which the customer knows.
        if (order.InAdvance > 0 && PaidAt(order, payments) is { } paid)
        {
            all.Add(new JourneyStep(order.InAdvance < order.Total ? "DepositPaid" : "Paid", null, null, paid));
        }

        all.AddRange(steps.Select(s => new JourneyStep(s.Kind.ToString(), s.Place, s.Note, s.At)));
        foreach (var shipment in shipments)
        {
            all.Add(new JourneyStep("Sent", shipment.Carrier, null, shipment.SentAt));
            if (shipment.ClosedAt is { } closed)
            {
                all.Add(new JourneyStep(shipment.Status == ShipmentStatus.Delivered ? "Delivered" : "CameBack", null, null, closed));
            }
        }

        if (order.Delivery == DeliveryMethod.Pickup && order.HandedOverAt is { } handedOver)
        {
            all.Add(new JourneyStep("PickedUp", null, null, handedOver));
        }

        if (order.CancelledAt is { } cancelled)
        {
            all.Add(new JourneyStep("Cancelled", null, null, cancelled));
        }

        return [.. all.OrderBy(s => s.At)];
    }

    /// <summary>When everything was there that the customer pays in advance. Less does not count, because the shop still waits then.</summary>
    private static DateTimeOffset? PaidAt(Order order, IEnumerable<PaymentInfo> payments)
    {
        var sum = 0m;
        foreach (var payment in payments.OrderBy(p => p.CreatedAt))
        {
            sum += payment.Amount;
            if (sum >= order.InAdvance)
            {
                return payment.CreatedAt;
            }
        }

        return null;
    }
}
