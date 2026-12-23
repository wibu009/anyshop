namespace AnyShop.Modules.Orders.Application.Orders.GetOrder;

/// <param name="Profit">The profit at the time of sale. A later price, cost or return does not change it.</param>
public sealed record OrderLineResponse(
    Guid Id, Guid VariantId, string ProductName, string Sku, decimal Quantity, decimal UnitPrice, decimal LineTotal,
    decimal UnitCost, decimal Profit, decimal ReturnedQuantity);
