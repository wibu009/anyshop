using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Inventory.Domain.Reorder;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Inventory.Infrastructure.Reorder;

internal sealed class ReorderRepository(AnyShopDbContext db) : IReorderRepository
{
    public Task<ReorderSuggestion?> FindAsync(Guid id, CancellationToken ct) => db.Set<ReorderSuggestion>().SingleOrDefaultAsync(s => s.Id == id, ct);

    public async Task<IReadOnlyList<ReorderSuggestion>> GetAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
        await db.Set<ReorderSuggestion>().Where(s => ids.Contains(s.Id)).ToListAsync(ct);

    public async Task<IReadOnlyList<ReorderSuggestion>> GetOpenAsync(IReadOnlyCollection<Guid> variantIds, CancellationToken ct) =>
        await db.Set<ReorderSuggestion>().Where(s => s.Status == SuggestionStatus.Open && variantIds.Contains(s.VariantId)).ToListAsync(ct);

    public async Task<IReadOnlyList<ReorderSuggestion>> GetOpenAtAsync(Guid locationId, CancellationToken ct) =>
        await db.Set<ReorderSuggestion>().Where(s => (s.Status == SuggestionStatus.Open || s.Status == SuggestionStatus.Accepted) && s.LocationId == locationId).ToListAsync(ct);

    public void Add(ReorderSuggestion suggestion) => db.Add(suggestion);
}
