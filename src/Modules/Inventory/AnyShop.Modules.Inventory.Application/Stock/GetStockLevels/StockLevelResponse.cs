namespace AnyShop.Modules.Inventory.Application.Stock.GetStockLevels;

/// <param name="Expired">The part that nobody may sell any more.</param>
/// <param name="Reserved">The part that online orders hold.</param>
public sealed record StockLevelResponse(Guid VariantId, Guid LocationId, decimal OnHand, decimal Reserved, decimal Expired);
