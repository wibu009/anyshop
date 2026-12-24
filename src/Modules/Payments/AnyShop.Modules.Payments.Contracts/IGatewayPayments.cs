using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Payments.Contracts;

/// <summary>
/// Payments through a gateway. Methods that talk to the gateway say so: they must run outside a transaction, because an
/// answer can take long. All others run inside one, with the order locked.
/// </summary>
public interface IGatewayPayments
{
    /// <summary>The name of the gateway that customers can pay with, or null.</summary>
    Task<string?> FindNameAsync(CancellationToken ct);

    /// <summary>Saves a new try to pay. The background work asks the gateway about it later, in case its message gets lost.</summary>
    Task<Result<Guid>> StartAsync(Guid orderId, decimal amount, DateTimeOffset expiresAt, CancellationToken ct);

    /// <summary>Talks to the gateway. The customer continues at the address.</summary>
    Task<Result<Uri>> OpenAsync(Guid paymentId, string text, Uri returnTo, string customerIp, CancellationToken ct);

    /// <summary>Reads a message that claims to come from a gateway, without changing anything.</summary>
    /// <returns>Null unless the signature proves it.</returns>
    Task<GatewayNews?> ReadAsync(string gateway, IReadOnlyDictionary<string, string> message, CancellationToken ct);

    /// <summary>What the gateway wants to hear about its message.</summary>
    IReadOnlyDictionary<string, string>? ReplyTo(string gateway, GatewayMessageOutcome outcome);

    /// <summary>Talks to the gateway.</summary>
    /// <returns>Null if the payment is known to be paid.</returns>
    Task<GatewayNews?> AskAsync(Guid paymentId, CancellationToken ct);

    /// <summary>Tries of an order that have no result yet, the newest first.</summary>
    Task<IReadOnlyList<Guid>> GetOpenAsync(Guid orderId, CancellationToken ct);

    /// <summary>Orders whose money the gateway keeps back at the moment.</summary>
    Task<IReadOnlyList<Guid>> GetHeldOrdersAsync(CancellationToken ct);

    /// <summary>Records what the gateway said. Money counts in the amount that the gateway confirms, and only once.</summary>
    /// <returns>True if money arrived that was not recorded before.</returns>
    Task<bool> RecordAsync(GatewayNews news, CancellationToken ct);

    /// <summary>Gives up waiting for a payment. Money that arrives later still counts.</summary>
    Task AbandonAsync(Guid paymentId, string detail, CancellationToken ct);

    /// <summary>Asks for money to go back the way it came (rule 6.6). The background work sends it to the gateway.</summary>
    /// <param name="owed">What the shop owes for the order.</param>
    /// <returns>False if the same request was already saved.</returns>
    Task<Result<bool>> RequestRefundAsync(Guid id, Guid paymentId, decimal amount, decimal owed, CancellationToken ct);

    Task<GatewayRefundInfo?> FindRefundAsync(Guid id, CancellationToken ct);

    /// <summary>The order that a payment is for.</summary>
    Task<Guid?> FindOrderAsync(Guid paymentId, CancellationToken ct);

    /// <summary>Talks to the gateway: sends the refund, or asks what became of it (rule 6.7).</summary>
    Task<GatewayRefundNews> SendRefundAsync(Guid id, bool isFirstTry, CancellationToken ct);

    Task RecordRefundAsync(Guid id, GatewayRefundNews news, CancellationToken ct);

    /// <summary>A person looked into the portal of the gateway, because it gave no clear answer.</summary>
    Task<Result> DecideRefundAsync(Guid id, bool isPaidBack, CancellationToken ct);

    /// <summary>All tries and refunds of an order.</summary>
    Task<GatewayMoney> GetAsync(Guid orderId, CancellationToken ct);

    /// <summary>What is on its way back to customers, by order.</summary>
    Task<IReadOnlyDictionary<Guid, decimal>> GetWaitingRefundsAsync(IReadOnlyCollection<Guid> orderIds, CancellationToken ct);
}

/// <summary>Something that a gateway confirmed about a payment. Only the payments module can make one.</summary>
/// <param name="OrderId">Null for the test payment of the owner.</param>
public sealed record GatewayNews(Guid PaymentId, Guid? OrderId, GatewayNewsKind Kind, decimal Amount, string? Number, string? Detail, DateTimeOffset ExpiresAt);

public enum GatewayNewsKind
{
    /// <summary>No answer, or one that proves nothing.</summary>
    Nothing,
    Waiting,
    Paid,
    Failed,

    /// <summary>The customer was charged, but the gateway keeps the money for now.</summary>
    Held,

    /// <summary>The owner removed the keys, so nobody can ask any more.</summary>
    KeysRemoved,

    /// <summary>This server cannot open the keys, for example because it was started with another "Secrets:Key".</summary>
    KeysUnreadable,
}

public enum GatewayMessageOutcome
{
    Recorded,
    AlreadyKnown,
    NotFound,
    NotSigned,
    TryAgain,
}

/// <param name="Number">The number of the refund at the gateway.</param>
public sealed record GatewayRefundNews(GatewayRefundNewsKind Kind, string? Detail = null, string? Number = null);

public enum GatewayRefundNewsKind
{
    Nothing,
    Waiting,
    Done,
    Refused,
}

public sealed record GatewayMoney(IReadOnlyList<GatewayPaymentInfo> Payments, IReadOnlyList<GatewayRefundInfo> Refunds);

/// <param name="Refundable">What can still go back through the gateway.</param>
public sealed record GatewayPaymentInfo(
    Guid Id, string Gateway, string Status, decimal Amount, decimal ReceivedAmount, string? Number, string? Detail, DateTimeOffset StartedAt, decimal Refundable);

public sealed record GatewayRefundInfo(
    Guid Id, Guid PaymentId, Guid OrderId, decimal Amount, string Status, bool NeedsPerson, string? Detail, DateTimeOffset RequestedAt, Actor RequestedBy);
