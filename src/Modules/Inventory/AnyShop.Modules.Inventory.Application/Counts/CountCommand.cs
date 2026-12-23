using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Inventory.Application.Counts;

/// <summary>A command for one stock count. Commands for the same count take turns.</summary>
public abstract record CountCommand(Guid Id) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"stock-count:{Id}";
}
