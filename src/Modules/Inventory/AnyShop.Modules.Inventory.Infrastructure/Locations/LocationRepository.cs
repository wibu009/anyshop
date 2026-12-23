using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Inventory.Domain.Locations;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Inventory.Infrastructure.Locations;

internal sealed class LocationRepository(AnyShopDbContext db) : ILocationRepository
{
    public Task<bool> ExistsAsync(Guid id, CancellationToken ct) => db.Set<Location>().AnyAsync(l => l.Id == id, ct);

    public Task<bool> ExistsAsync(string name, CancellationToken ct) => db.Set<Location>().AnyAsync(l => l.Name == name, ct);

    public void Add(Location location) => db.Add(location);
}
