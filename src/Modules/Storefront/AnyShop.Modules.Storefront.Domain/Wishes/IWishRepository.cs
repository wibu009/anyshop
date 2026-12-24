namespace AnyShop.Modules.Storefront.Domain.Wishes;

public interface IWishRepository
{
    Task<DesignWish?> FindAsync(Guid id, CancellationToken ct);

    /// <summary>The oldest wish comes first.</summary>
    Task<IReadOnlyList<DesignWish>> GetOpenAsync(CancellationToken ct);
    Task<bool> IsAnyOpenAsync(Guid draftId, CancellationToken ct);
    Task<bool> IsAnyOpenAsync(CancellationToken ct);
    /// <summary>A sign of life of a run, without waiting for anybody.</summary>
    /// <returns>False if the wish is finished, cancelled or taken by somebody else.</returns>
    Task<bool> KeepRunAsync(Guid id, Guid runId, DateTimeOffset now, CancellationToken ct);
    void Add(DesignWish wish);
    void Add(WishStep step);

    /// <summary>What a run used, without waiting for anybody.</summary>
    Task AddTokensAsync(Guid id, long tokens, CancellationToken ct);
}
