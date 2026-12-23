using AnyShop.Common.Domain;

namespace AnyShop.Modules.Orders.Domain.Returns;

public sealed record ReturnedItem(Guid OrderLineId, decimal Quantity, ReturnCondition Condition);
