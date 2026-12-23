using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Orders.Application.Orders.GetOrders;

/// <param name="Before">The last order of the previous page; the next page continues after it.</param>
[Requires(Permission.Sell, Permission.TakeReturns, Permission.ViewOrders)]
public sealed record GetOrdersQuery(Guid? Before) : IQuery<IReadOnlyList<OrderSummaryResponse>>;
