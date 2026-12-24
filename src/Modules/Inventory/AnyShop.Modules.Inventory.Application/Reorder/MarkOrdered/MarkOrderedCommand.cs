using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Inventory.Application.Reorder.MarkOrdered;

/// <summary>A person ordered these goods at the supplier, so they leave the list and nobody orders them twice.</summary>
[Requires(Permission.ReceiveGoods)]
public sealed record MarkOrderedCommand(List<Guid>? Ids) : ICommand<int>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => "reorder-suggestions";
}
