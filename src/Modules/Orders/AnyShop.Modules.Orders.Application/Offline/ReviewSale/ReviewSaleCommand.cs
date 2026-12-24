using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Orders.Application.Offline.ReviewSale;

/// <summary>
/// A person looked at an offline sale. If it is not in the books yet, it is recorded now, or stays out for good. A sale
/// that is in the books only leaves the list.
/// </summary>
[Requires(Permission.ReviewOfflineSales)]
public sealed record ReviewSaleCommand(Guid Id, bool IsReal, string? Note) : ICommand<Guid>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"order:{Id}";
}
