using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Domain.Versions;
using AnyShop.Modules.Identity.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Configuration.Application.Versions.GetVersions;

internal sealed class GetVersionsQueryHandler(IReadDb db, IActorNames actorNames)
    : IQueryHandler<GetVersionsQuery, IReadOnlyList<VersionSummaryResponse>>
{
    private const int PageSize = 100;

    public async Task<Result<IReadOnlyList<VersionSummaryResponse>>> HandleAsync(GetVersionsQuery query, CancellationToken ct)
    {
        var page = await db.Query<ConfigurationVersion>()
            .Where(v => query.Before == null || v.Number < query.Before)
            .OrderByDescending(v => v.Number).Take(PageSize)
            .Select(v => new { v.Number, v.Source, v.DraftId, v.RestoredVersion, v.PublishedAt, v.PublishedBy })
            .ToListAsync(ct);
        var names = await actorNames.LoadAsync(page.Select(v => v.PublishedBy), ct);
        return page.ConvertAll(v => new VersionSummaryResponse(
            v.Number, v.Source.ToString(), v.DraftId, v.RestoredVersion, v.PublishedAt, names[v.PublishedBy]));
    }
}
