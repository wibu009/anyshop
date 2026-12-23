using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Application.Features;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Configuration.Domain.Versions;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Configuration.Application.Versions.GetConfiguration;

internal sealed class GetConfigurationQueryHandler(IReadDb db, ConfigurationEngine engine, IEnumerable<FeatureDefinition> features)
    : IQueryHandler<GetConfigurationQuery, ConfigurationResponse>
{
    public async Task<Result<ConfigurationResponse>> HandleAsync(GetConfigurationQuery query, CancellationToken ct)
    {
        var current = await db.Query<ConfigurationVersion>().OrderByDescending(v => v.Number).FirstAsync(ct);
        var retired = new List<RetiredKeyResponse>();
        foreach (var section in engine.Sections)
        {
            retired.AddRange((await section.GetRetiredKeysAsync(ct)).Select(r => new RetiredKeyResponse(section.Name, r.Key, r.Name)));
        }

        return new ConfigurationResponse(current.Number, current.Snapshot.ToJson(),
            [.. features.OrderBy(f => f.Name).Select(f => new FeatureResponse(f.Key, f.Name, f.Description, FeaturesSection.IsEnabled(current.Snapshot, f)))], retired);
    }
}
