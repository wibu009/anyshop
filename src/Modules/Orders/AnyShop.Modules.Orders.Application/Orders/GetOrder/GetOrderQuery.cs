using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Orders.Application.Orders.GetOrder;

[Requires(Permission.Sell, Permission.TakeReturns, Permission.ViewOrders, Permission.ManageOnlineOrders,
    Permission.ConfirmPayments, Permission.ApproveRefunds)]
public sealed record GetOrderQuery(Guid Id) : IQuery<OrderResponse>;
