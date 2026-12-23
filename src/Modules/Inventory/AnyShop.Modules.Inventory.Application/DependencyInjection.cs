using AnyShop.Common.Application;
using AnyShop.Modules.Inventory.Application.Locations;
using AnyShop.Modules.Inventory.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.Modules.Inventory.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddInventoryApplication(this IServiceCollection services) =>
        services
            .AddHandlers(typeof(DependencyInjection).Assembly)
            .AddScoped<InventoryService>()
            .AddScoped<IInventory>(provider => provider.GetRequiredService<InventoryService>())
            .AddScoped<IStartupTask, LocationSeeder>();
}
