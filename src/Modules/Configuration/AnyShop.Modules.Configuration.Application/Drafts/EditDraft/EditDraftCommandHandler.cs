using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Contracts;

namespace AnyShop.Modules.Configuration.Application.Drafts.EditDraft;

internal sealed class EditDraftCommandHandler(IDraftEditor editor) : ICommandHandler<EditDraftCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(EditDraftCommand command, CancellationToken ct)
    {
        var edited = await editor.EditAsync(command.Id, command.Revision, command.Edits, [], ct);
        return edited.IsSuccess ? edited.Value.Id : edited.Error;
    }
}
