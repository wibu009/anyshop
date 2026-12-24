using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Storefront.Application.Design;

namespace AnyShop.Modules.Storefront.Application.Front.ShareDraft;

internal sealed class ShareDraftQueryHandler(IDraftEditor drafts, IConfigurationReader configuration, SharedDrafts shared) : IQueryHandler<ShareDraftQuery, SharedDraftResponse>
{
    public async Task<Result<SharedDraftResponse>> HandleAsync(ShareDraftQuery query, CancellationToken ct)
    {
        if (!shared.IsReady)
        {
            return FrontErrors.NoKey;
        }

        if (await drafts.FindAsync(query.DraftId, ct) is not { IsOpen: true })
        {
            return FrontErrors.NoDraft;
        }

        if (query.EventKey is { } key && (await configuration.GetDraftItemsAsync(query.DraftId, EventsSection.SectionName, ct))?.ContainsKey(key) != true)
        {
            return FrontErrors.NoEvent;
        }

        var (token, endsAt) = shared.Share(query.DraftId, query.EventKey);
        return new SharedDraftResponse(token, endsAt);
    }
}
