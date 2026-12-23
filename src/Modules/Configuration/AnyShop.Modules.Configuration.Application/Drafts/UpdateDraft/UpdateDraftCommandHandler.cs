using AnyShop.Common.Application;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Domain;
using AnyShop.Modules.Configuration.Domain.Drafts;
using AnyShop.Modules.Identity.Contracts;

namespace AnyShop.Modules.Configuration.Application.Drafts.UpdateDraft;

internal sealed class UpdateDraftCommandHandler(
    IDraftRepository drafts, ConfigurationEngine engine, IAuditLog audit, ICurrentActor currentActor, TimeProvider clock) : ICommandHandler<UpdateDraftCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(UpdateDraftCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        var title = checks.Text(command.Title, "title", "Title", 200);
        var changes = engine.ReadChanges(command.Changes, checks);
        if (!changes.IsSuccess)
        {
            return changes.Error;
        }

        if (await drafts.FindAsync(command.Id, ct) is not { } draft)
        {
            return ConfigurationErrors.DraftNotFound;
        }

        var before = DraftAudit.Content(draft);
        var edited = draft.Edit(command.Revision, title, changes.Value, currentActor.Get(), clock.GetUtcNow());
        if (!edited.IsSuccess)
        {
            return edited.Error;
        }

        audit.Record(DraftAudit.For(draft, "edited", "Edited") with { Before = before, After = DraftAudit.Content(draft) });
        return draft.Id;
    }
}
