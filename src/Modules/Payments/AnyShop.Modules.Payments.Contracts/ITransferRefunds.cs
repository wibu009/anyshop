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
    Task<Result<OrderBalance>> ApproveAsync(Guid id, CancellationToken ct);

    Task<Result> RejectAsync(Guid id, CancellationToken ct);

    /// <summary>Of one order, or the waiting ones of all orders.</summary>
    Task<IReadOnlyList<RefundRequestInfo>> GetAsync(Guid? orderId, CancellationToken ct);

    /// <summary>Removes bank accounts together with the other personal details of a customer (rule 10.2).</summary>
    Task ForgetDestinationsAsync(Guid orderId, CancellationToken ct);
}
