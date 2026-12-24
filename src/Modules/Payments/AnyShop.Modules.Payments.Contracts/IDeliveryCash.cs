using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Payments.Contracts;

/// <summary>Cash that carriers collect. They owe it to the shop until they pay it out (rule 6.8).</summary>
public interface IDeliveryCash
{
    /// <summary>What carriers still owe.</summary>
    Task<IReadOnlyList<PaymentInfo>> GetOwedAsync(CancellationToken ct);

    /// <summary>The last payouts of carriers.</summary>
    Task<IReadOnlyList<SettlementInfo>> GetSettlementsAsync(CancellationToken ct);

    /// <summary>Whether this settlement was already saved, so repeating it is no mistake.</summary>
    Task<bool> IsSavedAsync(Guid id, CancellationToken ct);

    /// <param name="cashShiftId">The drawer that got the cash. Empty if it went to the bank account.</param>
    /// <returns>False if the same settlement was already saved.</returns>
    Task<Result<bool>> SettleAsync(Guid id, IReadOnlyCollection<Guid> paymentIds, decimal received, string? note, CancellationToken ct, Guid? cashShiftId = null);
}
