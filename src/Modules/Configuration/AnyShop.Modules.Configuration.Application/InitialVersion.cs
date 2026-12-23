using System.Collections.ObjectModel;
using System.Text.Json.Nodes;
using AnyShop.Common.Application;
using AnyShop.Common.Application.Data;
using AnyShop.Modules.Configuration.Domain;
using AnyShop.Modules.Configuration.Domain.Versions;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Configuration.Application;

/// <summary>Turns what the shop already uses into version 1, so there is always a version to compare with and to return to.</summary>
internal sealed class InitialVersion(
    IVersionRepository versions, ConfigurationEngine engine, IUnitOfWork unitOfWork, TimeProvider clock) : IStartupTask
{
    public async Task RunAsync(CancellationToken ct) =>
        await unitOfWork.InTransactionAsync<bool>(ConfigurationLock.Key, async () =>
        {
            if (await versions.AnyAsync(ct))
            {
                return false;
            }

            var sections = new List<(string, IReadOnlyDictionary<string, JsonObject>)>();
            foreach (var section in engine.Sections)
            {
                sections.Add((section.Name, await section.ExportAsync(ct)));
            }

            versions.Add(ConfigurationVersion.Initial(ConfigurationSnapshot.Create(sections), clock.GetUtcNow()));
            return true;
        }, ct);
}
