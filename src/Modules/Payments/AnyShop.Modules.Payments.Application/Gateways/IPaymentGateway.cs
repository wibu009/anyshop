namespace AnyShop.Modules.Payments.Application.Gateways;

/// <summary>
/// The contract of a payment gateway. It only translates: it knows how to talk to one provider, and nothing about
/// orders, the database or limits. Every implementation must pass the contract tests.
/// </summary>
public interface IPaymentGateway
{
    GatewayInfo Info { get; }

    /// <summary>Starts a payment. The customer continues at the address.</summary>
    Task<Uri> StartAsync(GatewayAccount account, PaymentStart payment, CancellationToken ct);

    /// <summary>Asks what became of a payment. No answer is <see cref="PaymentState.Unknown"/>, not an exception.</summary>
    Task<PaymentAnswer> CheckAsync(GatewayAccount account, GatewayPaymentRef payment, CancellationToken ct);

    /// <summary>
    /// Sends money back to where it came from. Sending the same refund twice must not pay twice. No answer means that
    /// nobody knows yet, so ask with <see cref="CheckRefundAsync"/> before trying again (rule 6.7).
    /// </summary>
    Task<RefundAnswer> RefundAsync(GatewayAccount account, RefundOrder refund, CancellationToken ct);

    Task<RefundAnswer> CheckRefundAsync(GatewayAccount account, RefundOrder refund, CancellationToken ct);

    /// <summary>Reads a message that claims to come from the gateway.</summary>
    /// <returns>Null unless the signature proves it. Nothing else in the message may be used before that.</returns>
    NotifiedPayment? ReadNotification(GatewayAccount account, IReadOnlyDictionary<string, string> message);

    /// <summary>What the gateway wants to hear, so that it stops or continues sending the message.</summary>
    IReadOnlyDictionary<string, string> Reply(NotificationOutcome outcome);
}
