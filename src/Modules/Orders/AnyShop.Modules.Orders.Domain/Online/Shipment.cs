using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Orders.Domain.Online;

/// <summary>Goods that a carrier brings to the customer.</summary>
public sealed class Shipment
{
    private Shipment()
    {
    }

    public Guid Id { get; private set; }
    public Guid OrderId { get; private set; }
    public string Carrier { get; private set; } = null!;
    public string? TrackingCode { get; private set; }
    public ShipmentStatus Status { get; private set; }

    /// <summary>Why the last try did not work.</summary>
    public string? FailureReason { get; private set; }
    public DateTimeOffset SentAt { get; private set; }

    /// <summary>When the customer got the goods, or when they arrived back at the shop.</summary>
    public DateTimeOffset? ClosedAt { get; private set; }
    public Actor Actor { get; private set; } = null!;

    public static Shipment Send(Guid id, Guid orderId, string carrier, string? trackingCode, Actor actor, DateTimeOffset now) =>
        new()
        {
            Id = id, OrderId = orderId, Carrier = carrier, TrackingCode = trackingCode, Status = ShipmentStatus.OnTheWay, SentAt = now, Actor = actor,
        };

    public Result Deliver(DateTimeOffset now) => Close(ShipmentStatus.Delivered, now);

    /// <summary>The goods still belong to the shop, but they are not back yet, so the stock does not change (rule 6.8).</summary>
    public Result Fail(string reason)
    {
        if (ClosedAt is not null)
        {
            return OnlineOrderErrors.NotOnTheWay;
        }

        (Status, FailureReason) = (ShipmentStatus.Failed, reason);
        return Result.Success;
    }

    /// <summary>The carrier tries once more.</summary>
    public Result TryAgain()
    {
        if (ClosedAt is not null)
        {
            return OnlineOrderErrors.NotOnTheWay;
        }

        Status = ShipmentStatus.OnTheWay;
        return Result.Success;
    }

    public Result ComeBack(DateTimeOffset now) => Close(ShipmentStatus.CameBack, now);

    private Result Close(ShipmentStatus status, DateTimeOffset now)
    {
        if (ClosedAt is not null)
        {
            return OnlineOrderErrors.NotOnTheWay;
        }

        (Status, ClosedAt) = (status, now);
        return Result.Success;
    }
}
