using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Domain.Drafts;
using AnyShop.Modules.Identity.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Configuration.Application.Drafts.GetDrafts;

/// <summary>Open drafts first, then the latest closed ones.</summary>
internal sealed class GetDraftsQueryHandler(IReadDb db, IActorNames actorNames)
    : IQueryHandler<GetDraftsQuery, IReadOnlyList<DraftSummaryResponse>>
{
    private const int MaxDrafts = 100;

    public async Task<Result<IReadOnlyList<DraftSummaryResponse>>> HandleAsync(GetDraftsQuery query, CancellationToken ct)
    {
        var drafts = await db.Query<Draft>()
            .OrderByDescending(d => d.Status == DraftStatus.Open).ThenByDescending(d => d.UpdatedAt).Take(MaxDrafts)
            .Select(d => new { d.Id, d.Title, d.Status, d.Revision, d.ApprovedAt, d.CreatedBy, d.UpdatedAt })
            .ToListAsync(ct);
        var names = await actorNames.LoadAsync(drafts.Select(d => d.CreatedBy), ct);
        return drafts.ConvertAll(d => new DraftSummaryResponse(
            d.Id, d.Title, d.Status.ToString(), d.Revision, d.ApprovedAt is not null, names[d.CreatedBy], d.UpdatedAt));
    }
}
