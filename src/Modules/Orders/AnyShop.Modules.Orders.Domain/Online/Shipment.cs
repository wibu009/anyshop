using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Orders.Domain.Online;

/// <summary>Goods that a carrier, or somebody of the shop, brings to the customer.</summary>
public sealed class Shipment
{
    private Shipment()
    {
    }

    public Guid Id { get; private set; }
    public Guid OrderId { get; private set; }
    public string Carrier { get; private set; } = null!;
    public string? TrackingCode { get; private set; }

    /// <summary>Who of the shop brings it. Empty if a carrier does.</summary>
    public Guid? CourierId { get; private set; }
    public ShipmentStatus Status { get; private set; }

    /// <summary>What the carrier was told to collect. Money that arrives another way later does not change it.</summary>
    public decimal ToCollect { get; private set; }

    /// <summary>Why the last try did not work.</summary>
    public string? FailureReason { get; private set; }
    public DateTimeOffset SentAt { get; private set; }

    /// <summary>When the customer got the goods, or when they arrived back at the shop.</summary>
    public DateTimeOffset? ClosedAt { get; private set; }
    public Actor Actor { get; private set; } = null!;

    public static Shipment Send(Guid id, Guid orderId, string carrier, string? trackingCode, decimal toCollect, Actor actor, DateTimeOffset now, Guid? courierId = null) =>
        new()
        {
            Id = id, OrderId = orderId, Carrier = carrier, TrackingCode = trackingCode, CourierId = courierId, ToCollect = toCollect, Status = ShipmentStatus.OnTheWay,
            SentAt = now, Actor = actor,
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

    /// <summary>Somebody else of the shop brings it from now on.</summary>
    public void GiveTo(Guid courierId) => CourierId = courierId;

    /// <summary>Its texts may lead to the customer (rule 10.2).</summary>
    public void Forget() => (TrackingCode, FailureReason) = (null, null);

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
