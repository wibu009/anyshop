using AnyShop.Common.Application.Data;
using AnyShop.Modules.Configuration.Domain;
using AnyShop.Modules.Configuration.Domain.Versions;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Configuration.Application;

/// <summary>The configuration in use. Read once per request, so one request never mixes two versions.</summary>
internal sealed class PublishedConfiguration(IReadDb db)
{
    private ConfigurationSnapshot? _snapshot;

    public async Task<ConfigurationSnapshot> GetAsync(CancellationToken ct) =>
        _snapshot ??= await db.Query<ConfigurationVersion>().OrderByDescending(v => v.Number).Select(v => v.Snapshot).FirstAsync(ct);
}
