using AnyShop.Common.Application.Data;
using AnyShop.Modules.Storefront.Contracts;
using AnyShop.Modules.Storefront.Domain.Media;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Storefront.Application.Media;

internal sealed class MediaLibrary(IReadDb db) : IMediaLibrary
{
    public async Task<bool> ExistAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct)
    {
        var distinct = ids.Distinct().ToList();
        return distinct.Count == 0 || await db.Query<MediaFile>().CountAsync(m => distinct.Contains(m.Id) && m.DeletedAt == null, ct) == distinct.Count;
    }
}
