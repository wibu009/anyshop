using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Domain.Drafts;
using AnyShop.Modules.Identity.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Configuration.Application.Drafts.GetDrafts;

internal sealed class GetDraftsQueryHandler(IReadDb db, IActorNames actorNames)
    : IQueryHandler<GetDraftsQuery, IReadOnlyList<DraftSummaryResponse>>
{
    private const int PageSize = 100;

    public async Task<Result<IReadOnlyList<DraftSummaryResponse>>> HandleAsync(GetDraftsQuery query, CancellationToken ct)
    {
        var drafts = db.Query<Draft>().Where(d => (d.Status == DraftStatus.Open) == query.IsOpen);
        if (query.Before is { } before)
        {
            drafts = drafts.Where(d => d.Id.CompareTo(before) < 0);
        }

        // Draft IDs increase with time.
        var page = await drafts.OrderByDescending(d => d.Id).Take(PageSize)
            .Select(d => new { d.Id, d.Title, d.Status, d.Revision, d.ApprovedAt, d.CreatedBy, d.UpdatedBy, d.UpdatedAt })
            .ToListAsync(ct);
        var names = await actorNames.LoadAsync(page.SelectMany(d => new[] { d.CreatedBy, d.UpdatedBy }), ct);
        return page.ConvertAll(d => new DraftSummaryResponse(d.Id, d.Title, d.Status.ToString(), d.Revision, d.ApprovedAt is not null,
            names[d.CreatedBy], names[d.UpdatedBy], d.UpdatedAt));
    }
}
