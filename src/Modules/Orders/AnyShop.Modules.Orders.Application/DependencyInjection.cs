using AnyShop.Common.Application.Outbox;
using AnyShop.Common.Application;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Orders.Application.CounterSales;
using AnyShop.Modules.Orders.Application.Online;
using AnyShop.Modules.Orders.Application.Orders;
using AnyShop.Modules.Orders.Application.Orders.GetOrder;
using AnyShop.Modules.Orders.Application.Returns;
using Microsoft.Extensions.DependencyInjection;
using System.Reflection;

namespace AnyShop.Modules.Orders.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddOrdersApplication(this IServiceCollection services)
    {
        foreach (var setting in OrderSettings.All.Concat(WebShop.Settings))
        {
            services.AddSingleton(setting);
        }

        return services
            .AddHandlers(typeof(DependencyInjection).Assembly)
            .AddScoped<CounterSeller>()
            .AddScoped<ReturnDesk>()
            .AddScoped<OnlineSeller>()
            .AddScoped<OnlineDesk>()
            .AddScoped<OnlineOrderReader>()
            .AddScoped<OrderDebt>()
            .AddSingleton<PhoneGuesses>()
            .AddScoped<OnlinePayments>()
            .AddScoped<IOutboxHandler, GatewayPaymentWorker>()
            .AddScoped<IOutboxHandler, GatewayRefundWorker>()
            .AddScoped<OwedCash>()
            .AddScoped<IOrderWorker, OrderWorker>()
            .AddScoped<IShopActivity, ShopActivity>()
            .AddScoped<IStartupTask, OrderCurrencyCheck>();
    }
}
