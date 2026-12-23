using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Inventory.Domain.Stock;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Inventory.Application.Units.GetUnits;

internal sealed class GetUnitsQueryHandler(IReadDb db) : IQueryHandler<GetUnitsQuery, IReadOnlyList<UnitResponse>>
{
    private const int PageSize = 100;

    public async Task<Result<IReadOnlyList<UnitResponse>>> HandleAsync(GetUnitsQuery query, CancellationToken ct)
    {
        var units = db.Query<StockUnit>();
        if (query.VariantId is { } variantId)
        {
            units = units.Where(u => u.VariantId == variantId);
        }

        if (query.InStockOnly)
        {
            units = units.Where(u => u.Status == UnitStatus.InStock);
        }

        if (query.Before is { } before)
        {
            units = units.Where(u => u.Id.CompareTo(before) < 0);
        }

        return await units.OrderByDescending(u => u.Id).Take(PageSize)
            .Select(u => new UnitResponse(u.Id, u.VariantId, u.Serial, u.LocationId, u.Status.ToString(), u.UnitCost, u.Price, u.Note))
            .ToListAsync(ct);
    }
}
