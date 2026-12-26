using System.Reflection;
using AnyShop.Common.Application;
using AnyShop.Modules.Accounting.Contracts;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Inventory.Application.GoodsReceipts;
using AnyShop.Modules.Inventory.Application.GoodsReceipts.ReceiveGoods;
using AnyShop.Modules.Inventory.Application.Locations;
using AnyShop.Modules.Inventory.Application.Reports;
using AnyShop.Modules.Inventory.Application.Stock;
using AnyShop.Modules.Inventory.Application.Suppliers.SupplierAccounts;
using AnyShop.Modules.Inventory.Application.Units;
using AnyShop.Modules.Inventory.Application.WriteOffs;
using AnyShop.Modules.Inventory.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.Modules.Inventory.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddInventoryApplication(this IServiceCollection services) =>
        services
            .AddHandlers(typeof(DependencyInjection).Assembly)
            .AddScoped<IBookSource, GoodsBook>()
            .AddScoped<GoodsReceiver>()
            .AddScoped<IOpeningStock, OpeningStock>()
            .AddScoped<ISupplierNames, SupplierNames>()
            .AddScoped<SupplierLedger>()
            .AddScoped<IOpenDebts, SupplierLedger>()
            .AddScoped<Batches>()
            .AddScoped<StockKeeper>()
            .AddScoped<WriteOffDesk>()
            .AddScoped<IRepairStock, RepairStock>()
            .AddScoped<Reservations>()
            .AddScoped<UnitDesk>()
            .AddScoped<IInventory, InventoryService>()
            .AddScoped<IStockHistory, StockHistory>()
            .AddScoped<IPriceLocations, PriceLocations>()
            .AddScoped<IAvailability, Availability>()
            .AddScoped<IStartupTask, LocationSeeder>();
}
