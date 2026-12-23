using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Configuration.Domain.Drafts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Configuration.Infrastructure.Drafts;

internal sealed class DraftRepository(AnyShopDbContext db) : IDraftRepository
{
    public Task<Draft?> FindAsync(Guid id, CancellationToken ct) => db.Set<Draft>().SingleOrDefaultAsync(d => d.Id == id, ct);

    public Task<int> CountOpenAsync(Guid createdById, CancellationToken ct) =>
        db.Set<Draft>().CountAsync(d => d.Status == DraftStatus.Open && d.CreatedBy.Id == createdById, ct);

    public void Add(Draft draft) => db.Add(draft);
}
