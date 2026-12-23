using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Configuration.Application.Drafts.CreateDraft;

public sealed record CreateDraftCommand(string? Title, List<ChangeInput>? Changes) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => ConfigurationLock.Key;
}
