namespace AnyShop.Modules.Payments.Application.Gateways;

/// <param name="Reference">Unguessable and unique for every attempt.</param>
/// <param name="Text">Plain letters, digits and spaces, because banks change everything else.</param>
/// <param name="CustomerIp">Gateways ask for it to find fraud.</param>
public sealed record PaymentStart(
    Guid Reference, decimal Amount, string Currency, string Text, Uri ReturnTo, string CustomerIp, DateTimeOffset StartedAt, DateTimeOffset ExpiresAt);

/// <param name="StartedAt">Some gateways find a payment only together with its time.</param>
public sealed record GatewayPaymentRef(Guid Reference, DateTimeOffset StartedAt);

public enum PaymentState
{
    /// <summary>The gateway did not answer, or its answer proves nothing.</summary>
    Unknown,
    Waiting,
    Paid,
    Failed,

    /// <summary>The customer was charged, but the gateway keeps the money until it is sure.</summary>
    Held,
}

/// <param name="Amount">What the gateway confirms. It may differ from what the shop asked for (rule 6.2).</param>
/// <param name="Number">The number of the transaction at the gateway.</param>
public sealed record PaymentAnswer(PaymentState State, decimal Amount = 0, string? Number = null, string? Detail = null)
{
    public static readonly PaymentAnswer NoAnswer = new(PaymentState.Unknown);
}

public sealed record NotifiedPayment(Guid Reference, PaymentAnswer Answer);

/// <param name="Id">The same for every try, so the gateway can recognize a repetition.</param>
/// <param name="PaidAmount">The whole payment, because some gateways treat a part differently.</param>
public sealed record RefundOrder(
    Guid Id, GatewayPaymentRef Payment, string? PaymentNumber, decimal PaidAmount, decimal Amount, string Currency, string Text, DateTimeOffset RequestedAt);

public enum RefundState
{
    /// <summary>The gateway did not answer, or its answer proves nothing. The money may have left.</summary>
    Unknown,

    /// <summary>The gateway knows of no such refund, and it is safe to send it again.</summary>
    NotReceived,
    Waiting,
    Done,
    Refused,
}

/// <param name="Number">The number of the refund that the answer is about. It may be another one than the shop asked about.</param>
public sealed record RefundAnswer(RefundState State, string? Number = null, string? Detail = null)
{
    public static readonly RefundAnswer NoAnswer = new(RefundState.Unknown);
}

public enum NotificationOutcome
{
    Recorded,
    AlreadyKnown,
    NotFound,
    NotSigned,
    TryAgain,
}
