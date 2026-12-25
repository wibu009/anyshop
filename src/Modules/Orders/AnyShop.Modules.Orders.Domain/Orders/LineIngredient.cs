namespace AnyShop.Modules.Orders.Domain.Orders;

/// <summary>
/// What one piece of a line is made of (rule 2.15). Copied together with the cost, so the goods that leave the stock later are
/// the ones that the line says.
/// </summary>
public sealed record LineIngredient(Guid VariantId, decimal Amount, decimal UnitCost);
