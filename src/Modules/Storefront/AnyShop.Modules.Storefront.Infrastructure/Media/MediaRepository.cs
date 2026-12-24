using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Storefront.Domain.Media;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Storefront.Infrastructure.Media;

internal sealed class MediaRepository(AnyShopDbContext db) : IMediaRepository
{
    public Task<MediaFile?> FindAsync(Guid id, CancellationToken ct) => db.Set<MediaFile>().SingleOrDefaultAsync(m => m.Id == id, ct);

    public Task<MediaFile?> FindByHashAsync(string hash, CancellationToken ct) => db.Set<MediaFile>().SingleOrDefaultAsync(m => m.Hash == hash, ct);

    public Task<int> CountSinceAsync(Guid actorId, DateTimeOffset since, CancellationToken ct) => db.Set<MediaFile>().CountAsync(m => m.Actor.Id == actorId && m.CreatedAt >= since, ct);

    public Task<long> GetTotalSizeAsync(CancellationToken ct) => db.Set<MediaFile>().Where(m => m.DeletedAt == null).SumAsync(m => (long)m.Size, ct);

    public Task DeleteContentAsync(Guid id, CancellationToken ct) => db.Set<MediaContent>().Where(c => c.Id == id).ExecuteDeleteAsync(ct);

    public void Add(MediaFile file) => db.Add(file);

    public void Add(MediaContent content) => db.Add(content);
}
