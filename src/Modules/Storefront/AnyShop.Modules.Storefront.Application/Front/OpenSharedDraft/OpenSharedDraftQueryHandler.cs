using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Storefront.Application.Front.OpenSharedDraft;

internal sealed class OpenSharedDraftQueryHandler(SharedDrafts shared, DraftFront drafts) : IQueryHandler<OpenSharedDraftQuery, OpenedDraftResponse>
{
    public async Task<Result<OpenedDraftResponse>> HandleAsync(OpenSharedDraftQuery query, CancellationToken ct)
    {
        if (shared.Open(query.Token) is not { } link)
        {
            return FrontErrors.LinkEnded;
        }

        var draft = await drafts.ReadAsync(link.DraftId, events => FrontReader.FindEvent(events, link.EventKey), ct);
        return draft.IsSuccess ? new OpenedDraftResponse(draft.Value, link.EndsAt) : FrontErrors.LinkEnded;
    }
}
