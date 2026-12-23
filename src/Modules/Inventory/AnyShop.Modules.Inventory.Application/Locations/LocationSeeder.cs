using AnyShop.Common.Application;
using AnyShop.Common.Application.Data;
using AnyShop.Modules.Inventory.Domain.Locations;

namespace AnyShop.Modules.Inventory.Application.Locations;

internal sealed class LocationSeeder(ILocationRepository locations, IUnitOfWork unitOfWork, InventorySettings settings)
    : IStartupTask
{
    public async Task RunAsync(CancellationToken ct)
    {
        foreach (var name in settings.Locations)
        {
            if (!await locations.ExistsAsync(name, ct))
            {
                locations.Add(Location.Create(name));
            }
        }

        await unitOfWork.SaveChangesAsync(ct);
        var all = await locations.GetAllAsync(ct);
        if (all.Count > 0 && all.All(l => !l.SellsOnline))
        {
            all[0].SellOnline(true);
            await unitOfWork.SaveChangesAsync(ct);
        }
    }
}
