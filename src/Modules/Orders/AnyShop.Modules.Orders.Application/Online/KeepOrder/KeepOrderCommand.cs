using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Orders.Application.Online.KeepOrder;

/// <summary>Someone in the shop looked at the order, so it no longer ends by itself.</summary>
[Requires(Permission.ManageOnlineOrders)]
public sealed record KeepOrderCommand(Guid Id) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"order:{Id}";
}
