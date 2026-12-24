using System.Reflection;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Modules.Inventory.Application;
using AnyShop.Modules.Inventory.Application.Locations;
using AnyShop.Modules.Inventory.Domain.Counts;
using AnyShop.Modules.Inventory.Domain.GoodsReceipts;
using AnyShop.Modules.Inventory.Domain.Locations;
using AnyShop.Modules.Inventory.Domain.Reorder;
using AnyShop.Modules.Inventory.Domain.Stock;
using AnyShop.Modules.Inventory.Domain.Suppliers;
using AnyShop.Modules.Inventory.Domain.Transfers;
using AnyShop.Modules.Inventory.Domain.WriteOffs;
using AnyShop.Modules.Inventory.Infrastructure.Counts;
using AnyShop.Modules.Inventory.Infrastructure.GoodsReceipts;
using AnyShop.Modules.Inventory.Infrastructure.Locations;
using AnyShop.Modules.Inventory.Infrastructure.Reorder;
using AnyShop.Modules.Inventory.Infrastructure.Stock;
using AnyShop.Modules.Inventory.Infrastructure.Suppliers;
using AnyShop.Modules.Inventory.Infrastructure.Transfers;
using AnyShop.Modules.Inventory.Infrastructure.WriteOffs;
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
            .AddScoped<ISupplierRepository, SupplierRepository>()
            .AddScoped<IGoodsReceiptRepository, GoodsReceiptRepository>()
            .AddScoped<IWriteOffRepository, WriteOffRepository>()
            .AddScoped<ITransferRepository, TransferRepository>()
            .AddScoped<ICountRepository, CountRepository>()
            .AddScoped<IStockRepository, StockRepository>()
            .AddScoped<IReorderRepository, ReorderRepository>();
}
