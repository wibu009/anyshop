using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Payments.Domain;

/// <summary>All money that came in and went out for one order.</summary>
public sealed class OrderAccount(Guid orderId, IReadOnlyCollection<Payment> payments, IReadOnlyCollection<Refund> refunds, decimal onItsWay = 0)
{
    private readonly List<Refund> _refunds = [.. refunds];

    public decimal Paid => payments.Sum(p => p.Amount);

    /// <summary>What a gateway was asked to pay back. It may have left already, so nobody can pay it back a second time (rule 6.7).</summary>
    public decimal OnItsWay => onItsWay;
    public decimal Refunded => _refunds.Sum(r => r.Amount);

    /// <summary>What can still be paid back.</summary>
    public decimal Left => Paid - Refunded - OnItsWay;

    public decimal RefundedIn(PaymentMethod method) => _refunds.Where(r => r.Method == method).Sum(r => r.Amount);

    /// <param name="id">The ID of the request that led to it, so both can be found together.</param>
    /// <summary>Refunds can never exceed the money received (rule 6.5).</summary>
    public Result<Refund> Refund(Guid? returnId, PaymentMethod method, decimal amount, Guid? cashShiftId, Actor actor, DateTimeOffset now, Guid? id = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amount);
        if (amount > Left)
        {
            return PaymentErrors.RefundTooLarge;
        }

        var refund = Domain.Refund.Create(orderId, returnId, method, amount, cashShiftId, actor, now, id);
        _refunds.Add(refund);
        return refund;
    }
}
