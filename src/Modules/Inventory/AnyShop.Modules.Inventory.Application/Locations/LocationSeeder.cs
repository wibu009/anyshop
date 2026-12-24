using AnyShop.Common.Application;
using AnyShop.Common.Application.Data;
using AnyShop.Modules.Inventory.Domain.Locations;

namespace AnyShop.Modules.Inventory.Application.Locations;

internal sealed class LocationSeeder(ILocationRepository locations, IUnitOfWork unitOfWork, InventorySettings settings)
    : IStartupTask
{
    public async Task RunAsync(CancellationToken ct)
    {
        var known = await locations.GetAllAsync(ct);
        foreach (var name in settings.Locations.Where(name => !known.Any(l => l.SeededAs == name || l.Name == name)))
        {
            locations.Add(Location.Seed(name));
        }

        await unitOfWork.SaveChangesAsync(ct);
        var all = await locations.GetAllAsync(ct);
        if (all.All(l => !l.SellsOnline) && all.FirstOrDefault(l => l.ClosedAt is null) is { } first)
        {
            first.SellOnline(true);
            await unitOfWork.SaveChangesAsync(ct);
        }
    }
}
