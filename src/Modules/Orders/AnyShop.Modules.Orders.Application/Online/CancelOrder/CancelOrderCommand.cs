using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Orders.Application.Online.CancelOrder;

[Requires(Permission.ManageOnlineOrders)]
public sealed record CancelOrderCommand(Guid Id, string? Reason) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"online:{Id}";
}
