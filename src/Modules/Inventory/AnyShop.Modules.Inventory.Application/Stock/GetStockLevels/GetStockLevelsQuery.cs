using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Inventory.Application.Stock.GetStockLevels;

[SignedIn]
public sealed record GetStockLevelsQuery : IQuery<IReadOnlyList<StockLevelResponse>>;
