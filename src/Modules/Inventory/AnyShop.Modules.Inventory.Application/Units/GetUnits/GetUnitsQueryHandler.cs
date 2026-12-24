using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Inventory.Domain.Stock;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Inventory.Application.Units.GetUnits;

internal sealed class GetUnitsQueryHandler(IReadDb db, ICurrentAccess currentAccess) : IQueryHandler<GetUnitsQuery, IReadOnlyList<UnitResponse>>
{
    private const int PageSize = 100;

    public async Task<Result<IReadOnlyList<UnitResponse>>> HandleAsync(GetUnitsQuery query, CancellationToken ct)
    {
        var access = currentAccess.Get();
        var (locationIds, seesCosts) = (access.LocationIds, access.Has(Permission.ViewCosts));
        var units = db.Query<StockUnit>().Where(u => locationIds == null || locationIds.Contains(u.LocationId));
        if (query.VariantId is { } variantId)
        {
            units = units.Where(u => u.VariantId == variantId);
        }

        if (query.InStockOnly)
        {
            units = units.Where(u => u.Status == UnitStatus.InStock);
        }

        if (query.Serial is not null)
        {
            var serial = SerialNumber.Clean(query.Serial);
            units = units.Where(u => u.Serial == serial);
        }

        if (query.Before is { } before)
        {
            units = units.Where(u => u.Id.CompareTo(before) < 0);
        }

        return await units.OrderByDescending(u => u.Id).Take(PageSize)
            .Select(u => new UnitResponse(u.Id, u.VariantId, u.Serial, u.LocationId, u.Status.ToString(), seesCosts ? u.UnitCost : null, u.Price, u.Note))
            .ToListAsync(ct);
    }
}
