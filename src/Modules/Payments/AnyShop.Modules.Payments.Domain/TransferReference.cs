namespace AnyShop.Modules.Payments.Domain;

/// <summary>
/// What the bank wrote next to a transfer, usually with the name of the customer. It is apart from the payment, which
/// nobody can change, so it can be removed with the other personal details (rule 10.2).
/// </summary>
public sealed class TransferReference(Guid paymentId, string text)
{
    public Guid PaymentId { get; private set; } = paymentId;
    public string Text { get; private set; } = text;
}
