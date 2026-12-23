using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Storefront.Domain.Media;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Storefront.Application.Media.GetMedia;

internal sealed class GetMediaQueryHandler(IReadDb db) : IQueryHandler<GetMediaQuery, IReadOnlyList<MediaResponse>>
{
    private const int PageSize = 100;

    public async Task<Result<IReadOnlyList<MediaResponse>>> HandleAsync(GetMediaQuery query, CancellationToken ct)
    {
        var files = db.Query<MediaFile>().Where(m => !m.IsArchived);
        if (query.Before is { } before)
        {
            files = files.Where(m => m.Id.CompareTo(before) < 0);
        }

        return await files.OrderByDescending(m => m.Id).Take(PageSize)
            .Select(m => new MediaResponse(m.Id, m.Description, m.Width, m.Height, m.Size, m.IsArchived, m.CreatedAt)).ToListAsync(ct);
    }
}
