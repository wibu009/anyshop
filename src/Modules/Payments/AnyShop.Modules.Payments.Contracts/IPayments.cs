using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Payments.Contracts;

public enum OfflineCash
{
    /// <summary>It belongs to the open shift.</summary>
    InShift,

    /// <summary>The shift was open during the sale, and was closed before the server heard of it.</summary>
    ShiftClosed,

    /// <summary>No shift that was open at this location at that time.</summary>
    NoShift,
}

/// <summary>What other modules may use from payments. Changes must run inside a transaction.</summary>
public interface IPayments
{
    /// <summary>Records the full payment of a new counter sale. Refused if cash has no open shift to go to (rule 7.6).</summary>
    Task<Result<OrderBalance>> RecordSaleAsync(SalePayment payment, CancellationToken ct);

    /// <summary>
    /// Records what a customer paid at a till without a connection. The money is in the drawer already, so nothing is
    /// refused. If the shift was closed in the meantime, its cash was counted with this money, and it stays as it is
    /// (rule 7.7).
    /// </summary>
    Task<OfflineCash> RecordOfflineSaleAsync(SalePayment payment, DateTimeOffset paidAt, CancellationToken ct);

    /// <summary>A person saw this money on the bank account (rule 6.3). It counts even if it is too much, too little or too late.</summary>
    /// <param name="id">Chosen by the client. Recording the same one again changes nothing.</param>
    Task<Result<OrderBalance>> RecordTransferAsync(Guid id, Guid orderId, decimal amount, string? reference, CancellationToken ct);

    /// <summary>The customer paid the carrier.</summary>
    /// <param name="actor">Who says so, if nobody is signed in.</param>
    Task<OrderBalance> RecordCashOnDeliveryAsync(Guid orderId, decimal amount, CancellationToken ct, Actor? actor = null);

    Task<OrderBalance> GetBalanceAsync(Guid orderId, CancellationToken ct);

    /// <summary>The money that really went back. In an exchange, goods pay for goods, and that part is not in it.</summary>
    Task<decimal> GetPaidBackAsync(Guid orderId, CancellationToken ct);

    /// <summary>
    /// Records a refund. Refused if refunds would exceed the money received (rule 6.5), if the drawer does not
    /// hold that much cash, or if a refund limit is reached.
    /// </summary>
    Task<Result<OrderBalance>> RefundAsync(ReturnRefund refund, CancellationToken ct);

    /// <summary>
    /// Whoever collected the money for this order paid it back to the customer, such as a marketplace. It owes the shop less then.
    /// </summary>
    /// <returns>False if it did not collect that much. Then nothing is recorded.</returns>
    Task<bool> RefundByCollectorAsync(Guid orderId, Guid returnId, decimal amount, CancellationToken ct);

    /// <summary>Whether <see cref="RefundByCollectorAsync"/> would work.</summary>
    Task<bool> CanCollectorRefundAsync(Guid orderId, decimal amount, CancellationToken ct);

    /// <summary>Where the money of a refund would go now.</summary>
    /// <param name="exchangeCredit">What pays for other goods in the same moment.</param>
    Task<RefundSplit> SplitRefundAsync(Guid orderId, decimal amount, CancellationToken ct, decimal exchangeCredit = 0);

    Task<OrderMoney> GetMoneyAsync(Guid orderId, CancellationToken ct);
}
