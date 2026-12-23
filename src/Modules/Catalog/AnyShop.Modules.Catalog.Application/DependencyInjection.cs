using AnyShop.Common.Application;
using AnyShop.Modules.Catalog.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.Modules.Catalog.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddCatalogApplication(this IServiceCollection services) =>
        services
            .AddHandlers(typeof(DependencyInjection).Assembly)
            .AddScoped<ICatalog, CatalogService>();
}
