using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Inventory.Domain.Locations;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Inventory.Application.Locations.GetLocations;

internal sealed class GetLocationsQueryHandler(IReadDb db, ICurrentAccess access) : IQueryHandler<GetLocationsQuery, IReadOnlyList<LocationResponse>>
{
    public async Task<Result<IReadOnlyList<LocationResponse>>> HandleAsync(GetLocationsQuery query, CancellationToken ct)
    {
        var locationIds = access.Get().LocationIds;
        return await db.Query<Location>().Where(l => l.Id != Location.InTransitId && (locationIds == null || locationIds.Contains(l.Id)))
            .OrderBy(l => l.Name).Select(l => new LocationResponse(l.Id, l.Name, l.SellsOnline, l.Address, l.ClosedAt != null, l.Latitude, l.Longitude)).ToListAsync(ct);
    }
}
