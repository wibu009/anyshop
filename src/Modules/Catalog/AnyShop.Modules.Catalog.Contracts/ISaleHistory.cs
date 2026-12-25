namespace AnyShop.Modules.Catalog.Contracts;

/// <summary>What the catalog needs to know about sales. The orders module implements it.</summary>
public interface ISaleHistory
{
    /// <summary>Whether any of the variants was ever sold. Lock them first, so none can be sold in this moment.</summary>
    Task<bool> AnyAsync(IReadOnlyCollection<Guid> variantIds, CancellationToken ct);

    /// <summary>Whether a table ordered any of them and has not paid yet.</summary>
    Task<bool> IsOnTabAsync(IReadOnlyCollection<Guid> variantIds, CancellationToken ct);
}
