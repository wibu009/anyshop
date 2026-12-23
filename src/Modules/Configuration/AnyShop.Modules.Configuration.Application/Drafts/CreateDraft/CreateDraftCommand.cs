using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Configuration.Application.Drafts.CreateDraft;

[Requires(Permission.PrepareConfiguration)]
public sealed record CreateDraftCommand(string? Title, List<ChangeInput>? Changes) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => ConfigurationLock.Key;
}
