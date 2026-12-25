using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Inventory.Domain.Stock;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Inventory.Application.Stock.GetStockMovements;

internal sealed class GetStockMovementsQueryHandler(IReadDb db, IActorNames actorNames, ICurrentAccess currentAccess)
    : IQueryHandler<GetStockMovementsQuery, IReadOnlyList<MovementResponse>>
{
    private const int PageSize = 100;

    public async Task<Result<IReadOnlyList<MovementResponse>>> HandleAsync(GetStockMovementsQuery query, CancellationToken ct)
    {
        var access = currentAccess.Get();
        var (locationIds, seesCosts) = (access.LocationIds, access.Has(Permission.ViewCosts));
        var movements = db.Query<StockMovement>().Where(m => locationIds == null || locationIds.Contains(m.LocationId));
        if (query.VariantId is { } variantId)
        {
            movements = movements.Where(m => m.VariantId == variantId);
        }

        if (query.Before is { } before)
        {
            movements = movements.Where(m => m.Id < before);
        }

        var page = await movements.OrderByDescending(m => m.Id).Take(PageSize).ToListAsync(ct);
        var names = await actorNames.LoadAsync(page.Select(m => m.Actor), ct);
        var batchIds = page.Where(m => m.BatchId is not null).Select(m => m.BatchId!.Value).Distinct().ToList();
        var batches = batchIds.Count == 0 ? [] : await db.Query<StockBatch>().Where(b => batchIds.Contains(b.Id)).ToDictionaryAsync(b => b.Id, ct);
        return page.ConvertAll(m => new MovementResponse(
            m.Id, m.VariantId, m.LocationId, m.Quantity, seesCosts ? m.UnitCost : null, m.Reason.ToString(), m.SourceId, m.CreatedAt, names[m.Actor],
            m.BatchId is { } id ? new BatchLabel(batches[id].Code, batches[id].ExpiresOn == DateOnly.MaxValue ? null : batches[id].ExpiresOn) : null));
    }
}
