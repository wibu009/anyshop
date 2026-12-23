using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Orders.Application.Orders.GetOrder;

public sealed record GetOrderQuery(Guid Id) : IQuery<OrderResponse>;
