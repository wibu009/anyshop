using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Storefront.Domain.Media;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Storefront.Infrastructure.Media;

internal sealed class MediaRepository(AnyShopDbContext db) : IMediaRepository
{
    public Task<MediaFile?> FindAsync(Guid id, CancellationToken ct) => db.Set<MediaFile>().SingleOrDefaultAsync(m => m.Id == id, ct);

    public Task<MediaFile?> FindByHashAsync(string hash, CancellationToken ct) => db.Set<MediaFile>().SingleOrDefaultAsync(m => m.Hash == hash, ct);

    public void Add(MediaFile file) => db.Add(file);
}
