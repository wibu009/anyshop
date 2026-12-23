using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;

namespace AnyShop.Modules.Configuration.Application.Drafts.CreateDraft;

internal sealed class CreateDraftCommandValidator : IValidator<CreateDraftCommand>
{
    public void Validate(CreateDraftCommand command, InputChecks checks) => DraftLimits.Check(command.Changes, checks);
}
