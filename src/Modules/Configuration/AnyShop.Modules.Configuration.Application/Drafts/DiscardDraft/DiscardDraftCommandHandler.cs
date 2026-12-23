using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Domain;
using AnyShop.Modules.Configuration.Domain.Drafts;
using AnyShop.Modules.Identity.Contracts;

namespace AnyShop.Modules.Configuration.Application.Drafts.DiscardDraft;

internal sealed class DiscardDraftCommandHandler(IDraftRepository drafts, IAuditLog audit, TimeProvider clock)
    : ICommandHandler<DiscardDraftCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(DiscardDraftCommand command, CancellationToken ct)
    {
        if (await drafts.FindAsync(command.Id, ct) is not { } draft)
        {
            return ConfigurationErrors.DraftNotFound;
        }

        var discarded = draft.Discard(command.Revision, clock.GetUtcNow());
        if (!discarded.IsSuccess)
        {
            return discarded.Error;
        }

        audit.Record(DraftAudit.For(draft, "discarded", "Discarded"));
        return draft.Id;
    }
}
