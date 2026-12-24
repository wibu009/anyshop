using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Inventory.Domain.Locations;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Inventory.Infrastructure.Locations;

internal sealed class LocationRepository(AnyShopDbContext db) : ILocationRepository
{
    public async Task<Location?> FindAsync(Guid id, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is not null)
        {
            await db.ShareRowsAsync<Location>([id], ct);
        }

        return await db.Set<Location>().SingleOrDefaultAsync(l => l.Id == id && l.Id != Location.InTransitId, ct);
    }

    public async Task<Location?> LockAsync(Guid id, CancellationToken ct)
    {
        await db.LockRowsAsync<Location>([id], ct);
        return await db.Set<Location>().SingleOrDefaultAsync(l => l.Id == id && l.Id != Location.InTransitId, ct);
    }

    public async Task<IReadOnlyList<Location>> GetAllAsync(CancellationToken ct) => await db.Set<Location>().Where(l => l.Id != Location.InTransitId).OrderBy(l => l.Id).ToListAsync(ct);

    public async Task<IReadOnlyList<Location>> LockAllAsync(CancellationToken ct)
    {
        await db.LockRowsAsync<Location>(await db.Set<Location>().Select(l => l.Id).ToListAsync(ct), ct);
        return await GetAllAsync(ct);
    }

    public void Add(Location location) => db.Add(location);
}
