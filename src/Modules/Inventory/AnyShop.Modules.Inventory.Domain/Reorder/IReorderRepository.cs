namespace AnyShop.Modules.Inventory.Domain.Reorder;

public interface IReorderRepository
{
    Task<ReorderSuggestion?> FindAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<ReorderSuggestion>> GetAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct);
    Task<IReadOnlyList<ReorderSuggestion>> GetOpenAsync(IReadOnlyCollection<Guid> variantIds, CancellationToken ct);
    Task<IReadOnlyList<ReorderSuggestion>> GetOpenAtAsync(Guid locationId, CancellationToken ct);
    void Add(ReorderSuggestion suggestion);
}
