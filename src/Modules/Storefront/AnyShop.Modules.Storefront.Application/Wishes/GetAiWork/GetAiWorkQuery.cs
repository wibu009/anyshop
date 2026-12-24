using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Storefront.Application.Wishes.GetDraftActivity;
using AnyShop.Modules.Storefront.Domain.Wishes;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Storefront.Application.Wishes.GetAiWork;

/// <summary>What all AIs do now and did last, in all drafts. The newest comes first.</summary>
[OwnerOnly]
public sealed record GetAiWorkQuery : IQuery<IReadOnlyList<AiWorkResponse>>;

/// <param name="WorkerId">The AI in the server that works on it now.</param>
/// <param name="Tokens">What the provider counted, or a guess. 0 if the AI works on another computer.</param>
public sealed record AiWorkResponse(
    Guid Id, Guid DraftId, string Text, string Status, string? Answer, string? By, Guid? WorkerId, string AskedBy, long Tokens, DateTimeOffset CreatedAt, DateTimeOffset MovedAt, IReadOnlyList<StepResponse> Steps);

internal sealed class GetAiWorkQueryHandler(IReadDb db, IActorNames actorNames) : IQueryHandler<GetAiWorkQuery, IReadOnlyList<AiWorkResponse>>
{
    private const int MostShown = 20;

    public async Task<Result<IReadOnlyList<AiWorkResponse>>> HandleAsync(GetAiWorkQuery query, CancellationToken ct)
    {
        var wishes = await db.Query<DesignWish>().OrderByDescending(w => w.CreatedAt).Take(MostShown).ToListAsync(ct);
        var ids = wishes.ConvertAll(w => w.Id);
        var steps = (await db.Query<WishStep>().Where(s => ids.Contains(s.WishId)).OrderBy(s => s.At).ThenBy(s => s.Id).ToListAsync(ct)).ToLookup(s => s.WishId);
        var names = await actorNames.LoadAsync([.. wishes.Select(w => w.Actor)], ct);
        return wishes.ConvertAll(w => new AiWorkResponse(w.Id, w.DraftId, w.Text, w.Status.ToString(), w.Answer, w.DoneBy, w is { Status: WishStatus.Working, RunId: not null } ? w.DesignerId : null,
            names[w.Actor].Name, w.Tokens, w.CreatedAt, w.MovedAt, [.. steps[w.Id].TakeLast(StepResponse.Most).Select(s => new StepResponse(s.At, s.Text))]));
    }
}
