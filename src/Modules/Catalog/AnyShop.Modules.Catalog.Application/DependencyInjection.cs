using AnyShop.Modules.Catalog.Application.Prices;
using AnyShop.Modules.Catalog.Application.Recipes;
using AnyShop.Modules.Catalog.Application.Shop;
using AnyShop.Common.Application;
using AnyShop.Modules.Catalog.Application.Import;
using AnyShop.Modules.Catalog.Application.ProductTypes;
using AnyShop.Modules.Catalog.Application.Products;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Configuration.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.Modules.Catalog.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddCatalogApplication(this IServiceCollection services) =>
        services
            .AddHandlers(typeof(DependencyInjection).Assembly)
            .AddScoped<IStartupTask, ProductIndexer>()
            .AddScoped<SalePrices>()
            .AddScoped<IPriceList, PriceList>()
            .AddScoped<ShownRatings>()
            .AddScoped<RecipeBook>()
            .AddScoped<ProductImporter>()
            .AddScoped<ICatalog, CatalogService>()
            .AddScoped<IShownGoods, ShownGoods>()
            .AddScoped<IConfigurationSection, ProductTypesSection>();
}
