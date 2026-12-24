using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Contracts;

namespace AnyShop.Modules.Storefront.Application.Front.ShareDraft;

internal sealed class ShareDraftQueryHandler(IDraftEditor drafts, SharedDrafts shared) : IQueryHandler<ShareDraftQuery, SharedDraftResponse>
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

        var (token, endsAt) = shared.Share(query.DraftId, query.EventKey);
        return new SharedDraftResponse(token, endsAt);
    }
}
