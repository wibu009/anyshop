using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Storefront.Application.Front;
using AnyShop.Modules.Storefront.Domain.Wishes;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Storefront.Application.Wishes.GetDraftActivity;

internal sealed class GetDraftActivityQueryHandler(IDraftEditor drafts, IReadDb db) : IQueryHandler<GetDraftActivityQuery, DraftActivityResponse>
{
    private const int MostShown = 10;

    public async Task<Result<DraftActivityResponse>> HandleAsync(GetDraftActivityQuery query, CancellationToken ct)
    {
        if (await drafts.FindAsync(query.DraftId, ct) is not { } draft)
        {
            return FrontErrors.NoDraft;
        }

        var wishes = await db.Query<DesignWish>().Where(w => w.DraftId == query.DraftId).OrderByDescending(w => w.CreatedAt).Take(MostShown)
            .Select(w => new WishResponse(w.Id, w.Text, w.Status.ToString(), w.Answer, w.CreatedAt, w.MovedAt)).ToListAsync(ct);
        return new DraftActivityResponse(draft.Revision, draft.IsOpen, wishes);
    }
}
