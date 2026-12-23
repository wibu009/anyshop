using AnyShop.Common.Application;
using AnyShop.Modules.Orders.Application.Orders;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.Modules.Orders.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddOrdersApplication(this IServiceCollection services) =>
        services
            .AddHandlers(typeof(DependencyInjection).Assembly)
            .AddScoped<IStartupTask, OrderCurrencyCheck>();
}
