namespace AnyShop.Modules.Identity.Contracts;

public interface IColleagues
{
    /// <summary>Whether someone else than this person could approve a refund.</summary>
    Task<bool> CanApproveRefundsAsync(Guid exceptUserId, CancellationToken ct);

    /// <summary>Whether this person may say that a bank transfer arrived.</summary>
    Task<bool> MayTakeTransfersAsync(Guid userId, CancellationToken ct);

    /// <summary>Who may bring orders of this location to customers, by name.</summary>
    Task<IReadOnlyList<Colleague>> GetCouriersAsync(Guid locationId, CancellationToken ct);

    /// <summary>The largest discount in percent that this person may give. Null if there is no such person.</summary>
    Task<decimal?> FindMaxDiscountAsync(Guid userId, CancellationToken ct);
}

public sealed record Colleague(Guid Id, string Name);
