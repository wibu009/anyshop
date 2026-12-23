using System.Reflection;
using AnyShop.Common.Application;
using AnyShop.Modules.Orders.Application.CounterSales;
using AnyShop.Modules.Orders.Application.Orders;
using AnyShop.Modules.Orders.Application.Returns;
using AnyShop.Modules.Identity.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.Modules.Orders.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddOrdersApplication(this IServiceCollection services)
    {
        foreach (var setting in OrderSettings.All)
        {
            services.AddSingleton(setting);
        }

        return services
            .AddHandlers(typeof(DependencyInjection).Assembly)
            .AddScoped<CounterSeller>()
            .AddScoped<ReturnDesk>()
            .AddScoped<IShopActivity, ShopActivity>()
            .AddScoped<IStartupTask, OrderCurrencyCheck>();
    }
}
