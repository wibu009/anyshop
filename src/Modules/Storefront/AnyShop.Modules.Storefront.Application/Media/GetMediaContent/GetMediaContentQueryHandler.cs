using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Storefront.Domain.Media;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Storefront.Application.Media.GetMediaContent;

internal sealed class GetMediaContentQueryHandler(IReadDb db) : IQueryHandler<GetMediaContentQuery, MediaContentResponse>
{
    public async Task<Result<MediaContentResponse>> HandleAsync(GetMediaContentQuery query, CancellationToken ct) =>
        await db.Query<MediaFile>().Where(m => m.Id == query.Id && m.Content != null).Select(m => new MediaContentResponse(m.ContentType, m.Content!.Bytes)).SingleOrDefaultAsync(ct)
            is { } content ? content : MediaErrors.NotFound;
}
