using AnyShop.Common.Application;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Domain;
using AnyShop.Modules.Configuration.Domain.Versions;
using AnyShop.Modules.Identity.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Configuration.Application.Versions.RollBack;

internal sealed class RollBackCommandHandler(
    IVersionRepository versions, ConfigurationEngine engine, IAuditLog audit, ICurrentActor currentActor, TimeProvider clock)
    : ICommandHandler<RollBackCommand, int>
{
    public async Task<Result<int>> HandleAsync(RollBackCommand command, CancellationToken ct)
    {
        if (await versions.FindAsync(command.ToVersion, ct) is not { } earlier)
        {
            return ConfigurationErrors.VersionNotFound;
        }

        var current = await versions.GetCurrentAsync(ct);
        var next = current.RollBackTo(earlier, command.CurrentVersion, currentActor.Get(), clock.GetUtcNow());
        if (!next.IsSuccess)
        {
            return next.Error;
        }

        var applied = await engine.PutIntoUseAsync(current.Snapshot, next.Value.Snapshot, ct);
        if (!applied.IsSuccess)
        {
            return applied.Error;
        }

        versions.Add(next.Value);
        audit.Record(VersionAudit.For(current, next.Value, $"Rolled back to version {earlier.Number} as version {next.Value.Number}"));
        return next.Value.Number;
    }
}
