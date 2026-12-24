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
                db.Query<DesignerAccount>().Where(d => d.Id == w.DesignerId).Select(d => d.Name).FirstOrDefault(), w.CreatedAt, w.MovedAt)).ToListAsync(ct);
        return new DraftActivityResponse(draft.Revision, draft.IsOpen, wishes);
    }
}

internal sealed class GetDesignTeamQueryHandler(IDesignerRepository designers, DesignerAccounts accounts, IReadDb db) : IQueryHandler<GetDesignTeamQuery, IReadOnlyList<TeamMemberResponse>>
{
    public async Task<Result<IReadOnlyList<TeamMemberResponse>>> HandleAsync(GetDesignTeamQuery query, CancellationToken ct)
    {
        var busy = await db.Query<DesignWish>().Where(w => w.Status == WishStatus.Working && w.DesignerId != null).Select(w => w.DesignerId).ToListAsync(ct);
        var team = new List<TeamMemberResponse>();
        foreach (var d in await designers.GetAllAsync(ct))
        {
            var state = d.IsPaused ? DesignerState.Paused : await accounts.FindProblemAsync(d, ct) is not null ? DesignerState.Stopped
                : busy.Contains(d.Id) ? DesignerState.Busy : await accounts.CountTodayAsync(d.Id, ct) >= d.MostPerDay ? DesignerState.DoneForToday : DesignerState.Ready;
            team.Add(new TeamMemberResponse(d.Id, d.Name, d.Style, state));
        }

        return team;
    }
}
