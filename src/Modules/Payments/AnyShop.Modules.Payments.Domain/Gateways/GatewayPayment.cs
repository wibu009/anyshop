namespace AnyShop.Modules.Payments.Domain.Gateways;

public enum GatewayPaymentStatus
{
    Open,
    Paid,
    Failed,

    /// <summary>The customer was charged, but the gateway keeps the money until it is sure, for example because it suspects fraud.</summary>
    Held,

    /// <summary>The time was over without an answer. If the money arrives after all, it still counts.</summary>
    Abandoned,
}

/// <summary>
/// One try to pay through a gateway. An order can have several. Only what the gateway itself confirmed becomes a
/// <see cref="Payment"/>, which then has the same ID (rule 6.2).
/// </summary>
public sealed class GatewayPayment
{
    private GatewayPayment()
    {
    }

    /// <summary>The gateway gets it as the reference.</summary>
    public Guid Id { get; private set; }
    public Guid SetupId { get; private set; }

    /// <summary>Null for the test payment of the owner.</summary>
    public Guid? OrderId { get; private set; }
    public decimal Amount { get; private set; }
    public GatewayPaymentStatus Status { get; private set; }

    /// <summary>What the gateway confirmed. It can be more or less than what the shop asked for (rule 6.4).</summary>
    public decimal ReceivedAmount { get; private set; }

    /// <summary>The number of the transaction at the gateway.</summary>
    public string? Number { get; private set; }

    /// <summary>What the gateway said, in words.</summary>
    public string? Detail { get; private set; }
    public DateTimeOffset StartedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }

    public static GatewayPayment Start(Guid setupId, Guid? orderId, decimal amount, DateTimeOffset now, DateTimeOffset expiresAt) =>
        new()
        {
            // Not in the order of time, because everybody who pays can see it.
            Id = Guid.NewGuid(), SetupId = setupId, OrderId = orderId, Amount = amount, Status = GatewayPaymentStatus.Open, StartedAt = now, ExpiresAt = expiresAt,
        };

    /// <returns>False if it was paid before, so a repeated message counts once.</returns>
    public bool Pay(decimal amount, string? number, string? detail)
    {
        if (Status == GatewayPaymentStatus.Paid)
        {
            return false;
        }

        // Also after it seemed to have failed: the gateway knows better where the money is.
        (Status, ReceivedAmount, Number, Detail) = (GatewayPaymentStatus.Paid, amount, number, detail);
        return true;
    }

    public void Fail(string? detail)
    {
        if (Status != GatewayPaymentStatus.Paid)
        {
            (Status, Detail) = (GatewayPaymentStatus.Failed, detail);
        }
    }

    public void Hold(string? detail)
    {
        if (Status is GatewayPaymentStatus.Open or GatewayPaymentStatus.Held or GatewayPaymentStatus.Abandoned)
        {
            (Status, Detail) = (GatewayPaymentStatus.Held, detail);
        }
    }

    public void Abandon(string detail)
    {
        if (Status is GatewayPaymentStatus.Open or GatewayPaymentStatus.Held)
        {
            (Status, Detail) = (GatewayPaymentStatus.Abandoned, detail);
        }
    }

    public void Note(string detail) => Detail = Status == GatewayPaymentStatus.Open ? detail : Detail;
}
