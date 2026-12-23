using System.Reflection;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Modules.Storefront.Application;
using AnyShop.Modules.Storefront.Domain.Media;
using AnyShop.Modules.Storefront.Infrastructure.Media;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.Modules.Storefront.Infrastructure;

public static class StorefrontModule
{
    public static IServiceCollection AddStorefrontModule(this IServiceCollection services) =>
        services
            .AddStorefrontApplication()
            .AddEndpoints(Presentation.AssemblyReference.Assembly)
            .AddScoped<IMediaRepository, MediaRepository>();
}
