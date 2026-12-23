using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Domain;
using AnyShop.Modules.Configuration.Domain.Versions;
using AnyShop.Modules.Identity.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Configuration.Application.Versions.GetVersion;

internal sealed class GetVersionQueryHandler(IReadDb db, ConfigurationEngine engine, IActorNames actorNames)
    : IQueryHandler<GetVersionQuery, VersionResponse>
{
    public async Task<Result<VersionResponse>> HandleAsync(GetVersionQuery query, CancellationToken ct)
    {
        var versions = db.Query<ConfigurationVersion>();
        var version = await versions.SingleOrDefaultAsync(v => v.Number == query.Number, ct);
        if (version is null)
        {
            return ConfigurationErrors.VersionNotFound;
        }

        var previous = await versions.SingleOrDefaultAsync(v => v.Number == query.Number - 1, ct);
        var current = await versions.OrderByDescending(v => v.Number).FirstAsync(ct);
        var names = await actorNames.LoadAsync([version.PublishedBy], ct);
        return new VersionResponse(version.Number, current.Number, version.Source.ToString(), version.DraftId, version.RestoredVersion,
            version.PublishedAt, names[version.PublishedBy],
            DifferenceResponse.Between(previous?.Snapshot ?? ConfigurationSnapshot.Create([]), version.Snapshot),
            DifferenceResponse.Between(current.Snapshot, version.Snapshot), await engine.ValidateAsync(version.Snapshot, ct));
    }
}
