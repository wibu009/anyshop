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

    public void Add(DesignWish wish) => db.Add(wish);
}
