using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Orders.Domain.Orders;

namespace AnyShop.Modules.Orders.Application.Online;

/// <param name="Kind">Ordered, Paid, Packed, Sent, AtPlace, OutForDelivery, Delayed, Failed, TryAgain, Delivered, PickedUp, CameBack or Cancelled.</param>
/// <param name="Place">Who has the goods, or where they are.</param>
/// <param name="Note">Words for the customer.</param>
public sealed record JourneyStep(string Kind, string? Place, string? Note, DateTimeOffset At);

/// <summary>Everything that happened to an order so far, for the customer and for the shop.</summary>
internal static class Journey
{
    public static IReadOnlyList<JourneyStep> Of(Order order, IEnumerable<Shipment> shipments, IEnumerable<DeliveryStep> steps, DateTimeOffset? paidAt)
    {
        var all = new List<JourneyStep> { new("Ordered", null, null, order.CreatedAt) };
        // Cash on delivery is paid when the goods arrive, which the customer knows.
        if (paidAt is { } paid && order.PaymentChoice != PaymentChoice.OnReceipt)
        {
            all.Add(new JourneyStep("Paid", null, null, paid));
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
}
