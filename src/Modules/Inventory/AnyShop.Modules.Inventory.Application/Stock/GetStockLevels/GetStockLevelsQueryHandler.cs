using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Inventory.Domain.Stock;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Inventory.Application.Stock.GetStockLevels;

internal sealed class GetStockLevelsQueryHandler(IReadDb db, ICurrentAccess access, Batches batches)
    : IQueryHandler<GetStockLevelsQuery, IReadOnlyList<StockLevelResponse>>
{
    public async Task<Result<IReadOnlyList<StockLevelResponse>>> HandleAsync(GetStockLevelsQuery query, CancellationToken ct)
    {
        var locationIds = access.Get().LocationIds;
        var today = await batches.GetTodayAsync(ct);
        return await db.Query<StockLevel>().Where(l => locationIds == null || locationIds.Contains(l.LocationId))
            .Select(l => new StockLevelResponse(l.VariantId, l.LocationId, l.OnHand, l.Reserved,
                db.Query<StockBatch>().Where(b => b.VariantId == l.VariantId && b.LocationId == l.LocationId && b.ExpiresOn < today).Sum(b => b.OnHand))).ToListAsync(ct);
    }
}
