using AnyShop.Common.Application;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Domain;
using AnyShop.Modules.Configuration.Domain.Drafts;
using AnyShop.Modules.Configuration.Domain.Versions;
using AnyShop.Modules.Identity.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Configuration.Application.Drafts.ApproveDraft;

internal sealed class ApproveDraftCommandHandler(
    IDraftRepository drafts, IVersionRepository versions, ConfigurationEngine engine, IAuditLog audit,
    ICurrentActor currentActor, TimeProvider clock) : ICommandHandler<ApproveDraftCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(ApproveDraftCommand command, CancellationToken ct)
    {
        if (await drafts.FindAsync(command.Id, ct) is not { } draft)
        {
            return ConfigurationErrors.DraftNotFound;
        }

        var current = await versions.GetCurrentAsync(ct);
        var approved = draft.Approve(command.Revision, current.Number, currentActor.Get(), clock.GetUtcNow());
        if (!approved.IsSuccess)
        {
            return approved.Error;
        }

        var candidate = current.Snapshot.With(draft.Changes);
        if (current.Snapshot.DifferencesTo(candidate).Count == 0)
        {
            return ConfigurationErrors.NothingToPublish;
        }

        var problems = await engine.ValidateAsync(candidate, ct);
        if (problems.Count > 0)
        {
            return ConfigurationErrors.Invalid(problems.Select(p => p.Message).Distinct());
        }

        audit.Record(DraftAudit.For(draft, "approved", "Approved"));
        return draft.Id;
    }
}
