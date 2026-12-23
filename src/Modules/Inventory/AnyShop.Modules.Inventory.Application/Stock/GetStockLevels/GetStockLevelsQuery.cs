using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Inventory.Application.Stock.GetStockLevels;

public sealed record GetStockLevelsQuery : IQuery<IReadOnlyList<StockLevelResponse>>;
