using AnyShop.Common.Application;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Application.Versions;
using AnyShop.Modules.Configuration.Domain;
using AnyShop.Modules.Configuration.Domain.Drafts;
using AnyShop.Modules.Configuration.Domain.Versions;
using AnyShop.Modules.Identity.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Configuration.Application.Drafts.PublishDraft;

/// <summary>Saves the new version and puts it into use in one transaction, or changes nothing.</summary>
internal sealed class PublishDraftCommandHandler(
    IDraftRepository drafts, IVersionRepository versions, ConfigurationEngine engine, IAuditLog audit,
    ICurrentActor currentActor, TimeProvider clock) : ICommandHandler<PublishDraftCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(PublishDraftCommand command, CancellationToken ct)
    {
        if (await drafts.FindAsync(command.Id, ct) is not { } draft)
        {
            return ConfigurationErrors.DraftNotFound;
        }

        var current = await versions.GetCurrentAsync(ct);
        var (actor, now) = (currentActor.Get(), clock.GetUtcNow());
        var published = draft.Publish(command.Revision, current.Number, actor, now);
        if (!published.IsSuccess)
        {
            return published.Error;
        }

        var next = current.Next(current.Snapshot.With(draft.Changes), draft.Id, actor, now);
        var applied = await engine.PutIntoUseAsync(current.Snapshot, next.Snapshot, ct);
        if (!applied.IsSuccess)
        {
            return applied.Error;
        }

        versions.Add(next);
        audit.Record(VersionAudit.For(current, next, $"Published version {next.Number} from the draft \"{draft.Title}\""));
        return draft.Id;
    }
}
