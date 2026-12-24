using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Storefront.Application.Front.PreviewFront;

internal sealed class PreviewFrontQueryHandler(DraftFront drafts, FrontReader reader) : IQueryHandler<PreviewFrontQuery, FrontPreviewResponse>
{
    public Task<Result<FrontPreviewResponse>> HandleAsync(PreviewFrontQuery query, CancellationToken ct) => drafts.ReadAsync(query.DraftId, reader.FindEvent, ct);
}
