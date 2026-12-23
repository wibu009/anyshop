using System.Reflection;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.Common.Presentation.Endpoints;

public static class EndpointRegistration
{
    public static IServiceCollection AddEndpoints(this IServiceCollection services, Assembly assembly)
    {
        foreach (var type in assembly.GetTypes().Where(t => t is { IsClass: true, IsAbstract: false } && t.IsAssignableTo(typeof(IEndpoint))))
        {
            services.AddSingleton(typeof(IEndpoint), type);
        }

        return services;
    }

    public static void MapEndpoints(this IEndpointRouteBuilder api)
    {
        foreach (var endpoint in api.ServiceProvider.GetServices<IEndpoint>())
        {
            endpoint.Map(api);
        }
    }
}
