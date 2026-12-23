using AnyShop.Modules.Configuration.Domain;
using AnyShop.Common.Application;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Domain.Drafts;
using AnyShop.Modules.Configuration.Domain.Versions;
using AnyShop.Modules.Identity.Contracts;

namespace AnyShop.Modules.Configuration.Application.Drafts.CreateDraft;

internal sealed class CreateDraftCommandHandler(
    IDraftRepository drafts, IVersionRepository versions, ConfigurationEngine engine, IAuditLog audit,
    ICurrentActor currentActor, TimeProvider clock) : ICommandHandler<CreateDraftCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(CreateDraftCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        var title = checks.Text(command.Title, "title", "Title", 200);
        var changes = engine.ReadChanges(command.Changes, checks);
        if (!changes.IsSuccess)
        {
            return changes.Error;
        }

        var actor = currentActor.Get();
        if (!actor.IsHuman && await drafts.CountOpenAsync(actor.Id, ct) >= DraftLimits.MaxOpenDraftsPerAi)
        {
            return ConfigurationErrors.TooManyDrafts(DraftLimits.MaxOpenDraftsPerAi);
        }

        var current = await versions.GetCurrentAsync(ct);
        var draft = Draft.Create(title, changes.Value, current.Number, actor, clock.GetUtcNow());
        drafts.Add(draft);
        audit.Record(DraftAudit.For(draft, "created", "Created") with { After = DraftAudit.Content(draft) });
        return draft.Id;
    }
}
