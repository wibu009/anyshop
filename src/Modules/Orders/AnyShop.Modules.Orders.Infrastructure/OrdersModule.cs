using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Modules.Orders.Application;
using AnyShop.Modules.Orders.Application.Online;
using AnyShop.Modules.Orders.Domain.Customers;
using AnyShop.Modules.Orders.Domain.Offline;
using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Orders.Domain.Returns;
using AnyShop.Modules.Orders.Infrastructure.Customers;
using AnyShop.Modules.Orders.Infrastructure.Offline;
using AnyShop.Modules.Orders.Infrastructure.Online;
using AnyShop.Modules.Orders.Infrastructure.Orders;
using AnyShop.Modules.Orders.Infrastructure.Returns;
using AnyShop.Modules.Orders.Presentation.Online;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.Modules.Orders.Infrastructure;

public static class OrdersModule
{
    public static IServiceCollection AddOrdersModule(this IServiceCollection services, Uri webUrl) =>
        services
            .AddSingleton(new WebLinks(webUrl))
            .AddOrdersApplication()
            .AddEndpoints(Presentation.AssemblyReference.Assembly)
            .AddScoped<IOrderRepository, OrderRepository>()
            .AddScoped<ICustomerRepository, CustomerRepository>()
            .AddScoped<IReturnRepository, ReturnRepository>()
            .AddScoped<IOnlineOrderRepository, OnlineOrderRepository>()
            .AddScoped<IOfflineRepository, OfflineRepository>()
            .AddScoped(typeof(Answer<>))
            .AddHostedService<OrderWorkerService>();
}
