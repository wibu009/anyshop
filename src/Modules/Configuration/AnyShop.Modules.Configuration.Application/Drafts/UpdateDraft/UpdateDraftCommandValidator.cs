using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;

namespace AnyShop.Modules.Configuration.Application.Drafts.UpdateDraft;

internal sealed class UpdateDraftCommandValidator : IValidator<UpdateDraftCommand>
{
    public void Validate(UpdateDraftCommand command, InputChecks checks) => DraftLimits.Check(command.Changes, checks);
}
