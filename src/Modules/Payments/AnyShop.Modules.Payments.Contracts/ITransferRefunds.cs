using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Payments.Contracts;

/// <summary>Refunds to a bank account, in two steps (rule 6.6). The caller has locked the order.</summary>
public interface ITransferRefunds
{
    /// <param name="owed">What the shop still owes for the order. Waiting requests count against it.</param>
    /// <returns>False if the same request was already saved.</returns>
    Task<Result<bool>> RequestAsync(Guid id, Guid orderId, decimal amount, string destination, decimal owed, CancellationToken ct);

    Task<RefundRequestInfo?> FindAsync(Guid id, CancellationToken ct);

    /// <summary>
    /// Records the refund. The person who asked for it cannot approve it, unless nobody else could: then a fresh
    /// passkey check is needed.
    /// </summary>
    /// <param name="owed">What the shop owes for the order now. It may be less than when somebody asked.</param>
    Task<Result<OrderBalance>> ApproveAsync(Guid id, decimal owed, CancellationToken ct);

    Task<Result> RejectAsync(Guid id, CancellationToken ct);

    /// <summary>Of one order, or the waiting ones of all orders.</summary>
    Task<IReadOnlyList<RefundRequestInfo>> GetAsync(Guid? orderId, CancellationToken ct);

    /// <summary>Removes the bank accounts of a customer and what the bank wrote next to their transfers (rule 10.2).</summary>
    Task ForgetCustomerAsync(Guid orderId, CancellationToken ct);
}
