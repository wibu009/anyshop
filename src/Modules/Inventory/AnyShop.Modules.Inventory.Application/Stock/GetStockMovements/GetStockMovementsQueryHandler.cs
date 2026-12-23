using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Inventory.Domain.Stock;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Inventory.Application.Stock.GetStockMovements;

internal sealed class GetStockMovementsQueryHandler(IReadDb db, IActorNames actorNames)
    : IQueryHandler<GetStockMovementsQuery, IReadOnlyList<MovementResponse>>
{
    private const int PageSize = 100;

    public async Task<Result<IReadOnlyList<MovementResponse>>> HandleAsync(GetStockMovementsQuery query, CancellationToken ct)
    {
        var movements = db.Query<StockMovement>();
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
        return page.ConvertAll(m => new MovementResponse(
            m.Id, m.VariantId, m.LocationId, m.Quantity, m.UnitCost, m.Reason.ToString(), m.SourceId, m.CreatedAt, names[m.Actor]));
    }
}
