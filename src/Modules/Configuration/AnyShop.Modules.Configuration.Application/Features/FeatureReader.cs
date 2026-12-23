using AnyShop.Common.Application.Data;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Configuration.Domain.Versions;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Configuration.Application.Features;

internal sealed class FeatureReader(IReadDb db, IEnumerable<FeatureDefinition> features) : IFeatures
{
    public async Task<bool> IsEnabledAsync(string key, CancellationToken ct)
    {
        var feature = features.Single(f => f.Key == key);
        var snapshot = await db.Query<ConfigurationVersion>().OrderByDescending(v => v.Number).Select(v => v.Snapshot).FirstAsync(ct);
        return FeaturesSection.IsEnabled(snapshot, feature);
    }
}
