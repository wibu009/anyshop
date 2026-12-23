using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Orders.Application.Orders.GetOrders;

/// <param name="Before">The last order of the previous page; the next page continues after it.</param>
public sealed record GetOrdersQuery(Guid? Before) : IQuery<IReadOnlyList<OrderSummaryResponse>>;
