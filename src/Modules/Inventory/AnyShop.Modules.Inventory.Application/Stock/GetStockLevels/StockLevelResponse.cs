namespace AnyShop.Modules.Inventory.Application.Stock.GetStockLevels;

public sealed record StockLevelResponse(Guid VariantId, Guid LocationId, decimal OnHand);
