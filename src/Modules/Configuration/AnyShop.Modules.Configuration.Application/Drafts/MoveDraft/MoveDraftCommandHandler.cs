using AnyShop.Common.Application;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Domain;
using AnyShop.Modules.Configuration.Domain.Drafts;
using AnyShop.Modules.Configuration.Domain.Versions;
using AnyShop.Modules.Identity.Contracts;

namespace AnyShop.Modules.Configuration.Application.Drafts.MoveDraft;

internal sealed class MoveDraftCommandHandler(
    IDraftRepository drafts, IVersionRepository versions, IAuditLog audit, ICurrentActor currentActor, TimeProvider clock) : ICommandHandler<MoveDraftCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(MoveDraftCommand command, CancellationToken ct)
    {
        if (await drafts.FindAsync(command.Id, ct) is not { } draft)
        {
            return ConfigurationErrors.DraftNotFound;
        }

        var current = await versions.GetCurrentAsync(ct);
        var moved = draft.MoveToVersion(command.Revision, current.Number, currentActor.Get(), clock.GetUtcNow());
        if (!moved.IsSuccess)
        {
            return moved.Error;
        }

        if (draft.Revision != command.Revision)
        {
            audit.Record(DraftAudit.For(draft, "moved", $"Updated to version {current.Number}"));
        }

        return draft.Id;
    }
}
