using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Storefront.Application.Designer;
using AnyShop.Modules.Storefront.Application.Front;
using AnyShop.Modules.Storefront.Domain.Designer;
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
            .Select(w => new WishResponse(w.Id, w.Text, w.Status.ToString(), w.Answer,
                w.DoneBy ?? db.Query<DesignerAccount>().Where(d => d.Id == w.ChosenId).Select(d => d.Name).FirstOrDefault(), w.CreatedAt, w.MovedAt) { IsInShop = w.RunId != null }).ToListAsync(ct);
        if (wishes is [var newest, ..])
        {
            var steps = await db.Query<WishStep>().Where(s => s.WishId == newest.Id).OrderByDescending(s => s.At).ThenByDescending(s => s.Id).Take(StepResponse.Most)
                .Select(s => new StepResponse(s.At, s.Text)).ToListAsync(ct);
            steps.Reverse();
            wishes[0] = newest with { Steps = steps };
        }

        return new DraftActivityResponse(draft.Revision, draft.IsOpen, wishes);
    }
}

internal sealed class GetDesignTeamQueryHandler(IDesignerRepository designers, DesignerAccounts accounts, IReadDb db) : IQueryHandler<GetDesignTeamQuery, IReadOnlyList<TeamMemberResponse>>
{
    public async Task<Result<IReadOnlyList<TeamMemberResponse>>> HandleAsync(GetDesignTeamQuery query, CancellationToken ct)
    {
        var busy = await db.Query<DesignWish>().Where(w => w.Status == WishStatus.Working && w.RunId != null).Select(w => w.DesignerId).ToListAsync(ct);
        var team = new List<TeamMemberResponse>();
        foreach (var d in await designers.GetAllAsync(ct))
        {
            var state = await accounts.GetStateAsync(d, ct);
            team.Add(new TeamMemberResponse(d.Id, d.Name, d.Style, state == DesignerState.Ready && busy.Contains(d.Id) ? DesignerState.Busy : state));
        }

        return team;
    }
}
