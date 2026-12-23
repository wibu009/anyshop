using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Inventory.Domain.Stock;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Inventory.Application.Stock.GetStockLevels;

internal sealed class GetStockLevelsQueryHandler(IReadDb db)
    : IQueryHandler<GetStockLevelsQuery, IReadOnlyList<StockLevelResponse>>
{
    public async Task<Result<IReadOnlyList<StockLevelResponse>>> HandleAsync(GetStockLevelsQuery query, CancellationToken ct) =>
        await db.Query<StockLevel>().Select(l => new StockLevelResponse(l.VariantId, l.LocationId, l.OnHand)).ToListAsync(ct);
}
