using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Payments.Domain;

/// <summary>All money that came in and went out for one order.</summary>
public sealed class OrderAccount(Guid orderId, IReadOnlyCollection<Payment> payments, IReadOnlyCollection<Refund> refunds)
{
    public decimal Paid => payments.Sum(p => p.Amount);
    public decimal Refunded => refunds.Sum(r => r.Amount);

    /// <summary>Refunds can never exceed the money received (rule 6.5).</summary>
    public Result<Refund> RefundCash(Guid? returnId, decimal amount, Actor actor, DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amount);
        return Refunded + amount > Paid
            ? PaymentErrors.RefundTooLarge
            : Refund.Cash(orderId, returnId, amount, actor, now);
    }
}
