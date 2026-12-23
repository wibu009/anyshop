using AnyShop.Common.Domain;

namespace AnyShop.Modules.Payments.Domain;

/// <summary>Money received for an order. Rows are only ever added.</summary>
public sealed class Payment
{
    private Payment()
    {
    }

    public Guid Id { get; private set; }
    public Guid OrderId { get; private set; }
    public PaymentMethod Method { get; private set; }
    public decimal Amount { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public Actor Actor { get; private set; } = null!;

    public static Payment Cash(Guid orderId, decimal amount, Actor actor, DateTimeOffset now) =>
        new()
        {
            Id = Guid.CreateVersion7(), OrderId = orderId, Method = PaymentMethod.Cash, Amount = amount, Actor = actor, CreatedAt = now,
        };
}
