namespace AnyShop.Modules.Storefront.Domain.Wishes;

public interface IWishRepository
{
    Task<DesignWish?> FindAsync(Guid id, CancellationToken ct);

    /// <summary>The oldest wish comes first.</summary>
    Task<IReadOnlyList<DesignWish>> GetOpenAsync(CancellationToken ct);
    Task<bool> IsAnyOpenAsync(Guid draftId, CancellationToken ct);
    void Add(DesignWish wish);
}
