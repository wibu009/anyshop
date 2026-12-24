namespace AnyShop.Modules.Identity.Contracts;

public interface IColleagues
{
    /// <summary>Whether someone else than this person could approve a refund.</summary>
    Task<bool> CanApproveRefundsAsync(Guid exceptUserId, CancellationToken ct);

    /// <summary>The largest discount in percent that this person may give. Null if there is no such person.</summary>
    Task<decimal?> FindMaxDiscountAsync(Guid userId, CancellationToken ct);
}
