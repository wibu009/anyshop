using AnyShop.Common.Domain;

namespace AnyShop.Modules.Orders.Application.Orders.GetOrder;

public sealed record ReturnLineResponse(Guid OrderLineId, decimal Quantity, string Condition, decimal Amount);
