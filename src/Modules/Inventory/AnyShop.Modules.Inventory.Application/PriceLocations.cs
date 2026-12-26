using AnyShop.Common.Application.Data;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Inventory.Domain.Locations;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Inventory.Application;

internal sealed class PriceLocations(IReadDb db) : IPriceLocations
{
    public async Task<bool> ExistAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
        ids.Count == 0 || await db.Query<Location>().CountAsync(l => ids.Contains(l.Id) && l.Id != Location.InTransitId, ct) == ids.Count;
}
