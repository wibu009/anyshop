using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Inventory.Domain.Locations;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Inventory.Application.Locations.GetLocations;

internal sealed class GetLocationsQueryHandler(IReadDb db) : IQueryHandler<GetLocationsQuery, IReadOnlyList<LocationResponse>>
{
    public async Task<Result<IReadOnlyList<LocationResponse>>> HandleAsync(GetLocationsQuery query, CancellationToken ct) =>
        await db.Query<Location>().OrderBy(l => l.Name).Select(l => new LocationResponse(l.Id, l.Name)).ToListAsync(ct);
}
