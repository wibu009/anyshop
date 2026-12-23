using AnyShop.Common.Domain;

namespace AnyShop.Modules.Payments.Domain;

/// <summary>Money given back. Rows are only ever added. Created only through <see cref="OrderAccount"/>.</summary>
public sealed class Refund
{
    private Refund()
    {
    }

    public Guid Id { get; private set; }
    public Guid OrderId { get; private set; }

    /// <summary>Empty when money is refunded without goods coming back (rule 7.3).</summary>
    public Guid? ReturnId { get; private set; }
    public PaymentMethod Method { get; private set; }
    public decimal Amount { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public Actor Actor { get; private set; } = null!;

    internal static Refund Cash(Guid orderId, Guid? returnId, decimal amount, Actor actor, DateTimeOffset now) =>
        new()
        {
            Id = Guid.CreateVersion7(), OrderId = orderId, ReturnId = returnId, Method = PaymentMethod.Cash,
            Amount = amount, Actor = actor, CreatedAt = now,
        };
}
