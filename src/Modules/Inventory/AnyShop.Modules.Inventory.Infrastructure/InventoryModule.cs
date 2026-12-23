using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Modules.Inventory.Application;
using AnyShop.Modules.Inventory.Application.Locations;
using AnyShop.Modules.Inventory.Domain.GoodsReceipts;
using AnyShop.Modules.Inventory.Domain.Locations;
using AnyShop.Modules.Inventory.Domain.Stock;
using AnyShop.Modules.Inventory.Infrastructure.GoodsReceipts;
using AnyShop.Modules.Inventory.Infrastructure.Locations;
using AnyShop.Modules.Inventory.Infrastructure.Stock;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.Modules.Inventory.Infrastructure;

public static class InventoryModule
{
    public static IServiceCollection AddInventoryModule(this IServiceCollection services, InventorySettings settings) =>
        services
            .AddInventoryApplication()
            .AddEndpoints(Presentation.AssemblyReference.Assembly)
            .AddSingleton(settings)
            .AddScoped<ILocationRepository, LocationRepository>()
            .AddScoped<IGoodsReceiptRepository, GoodsReceiptRepository>()
            .AddScoped<IStockRepository, StockRepository>();
}
