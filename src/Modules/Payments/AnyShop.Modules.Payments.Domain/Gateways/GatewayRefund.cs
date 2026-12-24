using AnyShop.Common.Domain;

namespace AnyShop.Modules.Payments.Domain.Gateways;

public enum GatewayRefundStatus
{
    /// <summary>Asked for. Nobody knows yet whether the money left (rule 6.7).</summary>
    Waiting,
    Done,
    Refused,
}

/// <summary>
/// Money that goes back the way it came. It becomes a <see cref="Refund"/> with the same ID only when the gateway
/// confirms it. Until then its amount cannot be paid back in another way.
/// </summary>
public sealed class GatewayRefund
{
    private GatewayRefund()
    {
    }

    public Guid Id { get; private set; }
    public Guid PaymentId { get; private set; }
    public Guid OrderId { get; private set; }
    public decimal Amount { get; private set; }
    public GatewayRefundStatus Status { get; private set; }

    /// <summary>The gateway gives no clear answer, so somebody has to look into its portal.</summary>
    public bool NeedsPerson { get; private set; }
    public string? Detail { get; private set; }

    /// <summary>The number of the refund at the gateway. It tells two refunds of the same amount apart.</summary>
    public string? Number { get; private set; }
    public DateTimeOffset RequestedAt { get; private set; }
    public Actor RequestedBy { get; private set; } = null!;
    public DateTimeOffset? ClosedAt { get; private set; }

    public static GatewayRefund Request(Guid id, GatewayPayment payment, decimal amount, Actor actor, DateTimeOffset now) =>
        new()
        {
            Id = id, PaymentId = payment.Id, OrderId = payment.OrderId!.Value, Amount = amount, Status = GatewayRefundStatus.Waiting,
            RequestedAt = now, RequestedBy = actor,
        };

    /// <returns>False if it was closed before.</returns>
    public bool Close(bool isDone, string? detail, DateTimeOffset now)
    {
        if (Status != GatewayRefundStatus.Waiting)
        {
            return false;
        }

        (Status, Detail, ClosedAt, NeedsPerson) = (isDone ? GatewayRefundStatus.Done : GatewayRefundStatus.Refused, detail, now, false);
        return true;
    }

    public void Identify(string number) => Number ??= number;

    public void AskPerson(string detail) => (NeedsPerson, Detail) = (Status == GatewayRefundStatus.Waiting, detail);
}
