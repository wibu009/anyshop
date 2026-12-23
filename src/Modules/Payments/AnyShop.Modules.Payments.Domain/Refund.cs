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

    /// <summary>The drawer that the cash came from.</summary>
    public Guid? CashShiftId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public Actor Actor { get; private set; } = null!;

    internal static Refund Create(
        Guid orderId, Guid? returnId, PaymentMethod method, decimal amount, Guid? cashShiftId, Actor actor, DateTimeOffset now, Guid? id) =>
        new()
        {
            Id = id ?? Guid.CreateVersion7(), OrderId = orderId, ReturnId = returnId, Method = method, Amount = amount,
            CashShiftId = cashShiftId, Actor = actor, CreatedAt = now,
        };
}
