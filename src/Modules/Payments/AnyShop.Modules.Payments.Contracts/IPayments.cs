using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Payments.Contracts;

/// <summary>What other modules may use from payments.</summary>
public interface IPayments
{
    /// <summary>Records the full payment of a new counter sale.</summary>
    Task<OrderBalance> RecordCashPaymentAsync(Guid orderId, decimal amount, CancellationToken ct);

    /// <summary>
    /// Records a cash refund. Refused if refunds would exceed the money received (rule 6.5). Must run inside a
    /// transaction.
    /// </summary>
    Task<Result<OrderBalance>> RefundCashAsync(Guid orderId, Guid? returnId, decimal amount, CancellationToken ct);

    Task<OrderMoney> GetMoneyAsync(Guid orderId, CancellationToken ct);
}
