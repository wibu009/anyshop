using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Inventory.Application.Reorder.DecideSuggestion;

/// <summary>A person says whether the shop orders it. Ordering itself happens outside AnyShop, at the supplier.</summary>
[Requires(Permission.ReceiveGoods)]
public sealed record DecideSuggestionCommand(Guid Id, bool IsAccepted) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => "reorder-suggestions";
}
