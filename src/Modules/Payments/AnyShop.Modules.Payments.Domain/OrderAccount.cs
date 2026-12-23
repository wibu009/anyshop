using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Payments.Domain;

/// <summary>All money that came in and went out for one order.</summary>
public sealed class OrderAccount(Guid orderId, IReadOnlyCollection<Payment> payments, IReadOnlyCollection<Refund> refunds)
{
    private readonly List<Refund> _refunds = [.. refunds];

    public decimal Paid => payments.Sum(p => p.Amount);
    public decimal Refunded => _refunds.Sum(r => r.Amount);

    public decimal RefundedIn(PaymentMethod method) => _refunds.Where(r => r.Method == method).Sum(r => r.Amount);

    /// <summary>Refunds can never exceed the money received (rule 6.5).</summary>
    public Result<Refund> Refund(Guid? returnId, PaymentMethod method, decimal amount, Guid? cashShiftId, Actor actor, DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amount);
        if (Refunded + amount > Paid)
        {
            return PaymentErrors.RefundTooLarge;
        }

        var refund = Domain.Refund.Create(orderId, returnId, method, amount, cashShiftId, actor, now);
        _refunds.Add(refund);
        return refund;
    }
}
