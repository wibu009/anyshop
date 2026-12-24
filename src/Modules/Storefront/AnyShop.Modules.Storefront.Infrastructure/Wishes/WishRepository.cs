using System.Linq.Expressions;
using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Storefront.Domain.Wishes;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Storefront.Infrastructure.Wishes;

internal sealed class WishRepository(AnyShopDbContext db) : IWishRepository
{
    private static readonly Expression<Func<DesignWish, bool>> Open = w => w.Status == WishStatus.Waiting || w.Status == WishStatus.Working;

    public Task<DesignWish?> FindAsync(Guid id, CancellationToken ct) => db.Set<DesignWish>().SingleOrDefaultAsync(w => w.Id == id, ct);

    public async Task<IReadOnlyList<DesignWish>> GetOpenAsync(CancellationToken ct) =>
        await db.Set<DesignWish>().Where(Open).OrderBy(w => w.CreatedAt).ThenBy(w => w.Id).ToListAsync(ct);

    public Task<bool> IsAnyOpenAsync(Guid draftId, CancellationToken ct) => db.Set<DesignWish>().Where(Open).AnyAsync(w => w.DraftId == draftId, ct);

    public Task<bool> IsAnyOpenAsync(CancellationToken ct) => db.Set<DesignWish>().AnyAsync(Open, ct);

    public async Task<bool> KeepRunAsync(Guid id, Guid runId, DateTimeOffset now, CancellationToken ct) =>
        await db.Set<DesignWish>().Where(w => w.Id == id && w.RunId == runId && w.Status == WishStatus.Working).ExecuteUpdateAsync(s => s.SetProperty(w => w.MovedAt, now), ct) == 1;

    public void Add(DesignWish wish) => db.Add(wish);

    public void Add(WishStep step) => db.Add(step);

    public Task AddTokensAsync(Guid id, long tokens, CancellationToken ct) =>
        db.Set<DesignWish>().Where(w => w.Id == id).ExecuteUpdateAsync(s => s.SetProperty(w => w.Tokens, w => w.Tokens + tokens), ct);
}
