using System.Reflection;
using AnyShop.Common.Application;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Inventory.Application.Locations;
using AnyShop.Modules.Inventory.Application.Units;
using AnyShop.Modules.Inventory.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.Modules.Inventory.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddInventoryApplication(this IServiceCollection services) =>
        services
            .AddHandlers(typeof(DependencyInjection).Assembly)
            .AddScoped<StockKeeper>()
            .AddScoped<UnitDesk>()
            .AddScoped<IInventory, InventoryService>()
            .AddScoped<IStockHistory, StockHistory>()
            .AddScoped<IStartupTask, LocationSeeder>();
}
