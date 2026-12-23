using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Payments.Contracts;

/// <summary>What other modules may use from payments. Changes must run inside a transaction.</summary>
public interface IPayments
{
    /// <summary>Records the full payment of a new counter sale. Refused if cash has no open shift to go to (rule 7.6).</summary>
    Task<Result<OrderBalance>> RecordSaleAsync(SalePayment payment, CancellationToken ct);

    /// <summary>
    /// Records a refund. Refused if refunds would exceed the money received (rule 6.5), if the drawer does not
    /// hold that much cash, or if a refund limit is reached.
    /// </summary>
    Task<Result<OrderBalance>> RefundAsync(ReturnRefund refund, CancellationToken ct);

    Task<OrderMoney> GetMoneyAsync(Guid orderId, CancellationToken ct);
}
