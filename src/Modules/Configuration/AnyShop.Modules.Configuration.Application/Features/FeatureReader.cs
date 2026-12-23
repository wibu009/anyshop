using AnyShop.Modules.Configuration.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Configuration.Application.Features;

internal sealed class FeatureReader(PublishedConfiguration configuration, IEnumerable<FeatureDefinition> features) : IFeatures
{
    public async Task<bool> IsEnabledAsync(string key, CancellationToken ct) =>
        FeaturesSection.IsEnabled(await configuration.GetAsync(ct), features.Single(f => f.Key == key));
}
