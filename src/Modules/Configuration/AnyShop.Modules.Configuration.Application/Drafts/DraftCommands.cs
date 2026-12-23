using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Configuration.Application.Drafts;

/// <summary>The revision a person or AI looked at. The command is refused if the draft has a newer one.</summary>
public abstract record DraftCommand(Guid Id, int Revision) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => ConfigurationLock.Key;
}
