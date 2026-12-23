using AnyShop.Common.Application;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Catalog.Application.ProductTypes;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.Modules.Catalog.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddCatalogApplication(this IServiceCollection services) =>
        services
            .AddHandlers(typeof(DependencyInjection).Assembly)
            .AddScoped<ICatalog, CatalogService>()
            .AddScoped<IConfigurationSection, ProductTypesSection>();
}
