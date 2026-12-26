using AnyShop.Modules.Orders.Infrastructure.Marketplaces;
using AnyShop.Modules.Orders.Domain.Marketplaces;
using AnyShop.Modules.Orders.Application.Marketplaces;
using AnyShop.Modules.Orders.Infrastructure.Reviews;
using AnyShop.Modules.Orders.Infrastructure.Accounts;
using AnyShop.Modules.Orders.Domain.Reviews;
using AnyShop.Modules.Orders.Domain.Accounts;
using AnyShop.Modules.Orders.Application.Accounts;
using AnyShop.Common.Infrastructure.Data;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Modules.Orders.Application;
using AnyShop.Modules.Orders.Application.Online;
using AnyShop.Modules.Orders.Application.Online.Carriers;
using AnyShop.Modules.Orders.Domain.Customers;
using AnyShop.Modules.Orders.Domain.Making;
using AnyShop.Modules.Orders.Domain.Offline;
using AnyShop.Modules.Orders.Domain.Online;
using AnyShop.Modules.Orders.Domain.Orders;
using AnyShop.Modules.Orders.Domain.Repairs;
using AnyShop.Modules.Orders.Domain.Returns;
using AnyShop.Modules.Orders.Domain.Tables;
using AnyShop.Modules.Orders.Domain.Tabs;
using AnyShop.Modules.Orders.Infrastructure.Customers;
using AnyShop.Modules.Orders.Infrastructure.Making;
using AnyShop.Modules.Orders.Infrastructure.Offline;
using AnyShop.Modules.Orders.Infrastructure.Online;
using AnyShop.Modules.Orders.Infrastructure.Online.Carriers;
using AnyShop.Modules.Orders.Infrastructure.Orders;
using AnyShop.Modules.Orders.Infrastructure.Repairs;
using AnyShop.Modules.Orders.Infrastructure.Returns;
using AnyShop.Modules.Orders.Infrastructure.Tables;
using AnyShop.Modules.Orders.Infrastructure.Tabs;
using AnyShop.Modules.Orders.Presentation.Online;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.Modules.Orders.Infrastructure;

public static class OrdersModule
{
    public static IServiceCollection AddOrdersModule(this IServiceCollection services, Uri webUrl, CarrierOptions carriers, MarketplaceOptions marketplaces, bool allowHttpCookies, SampleCustomer sampleCustomer)
    {
        services.AddHttpClient<MarketHttp>(http => (http.Timeout, http.MaxResponseContentBufferSize) = (TimeSpan.FromSeconds(20), MarketHttp.MostBytes))
            // An address that is not in the configuration of the server is never called, also not by a redirect.
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false });
        services.AddHttpClient<CarrierHttp>(http => (http.Timeout, http.MaxResponseContentBufferSize) = (TimeSpan.FromSeconds(20), CarrierHttp.MostBytes))
            // An address that is not in the configuration of the server is never called, also not by a redirect.
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false });
        return services
            .AddSingleton(carriers)
            .AddSingleton(marketplaces)
            .AddSingleton(new MarketplaceRules(marketplaces.Simulator is not null))
            .AddScoped<IMarketplace, ShopeeMarketplace>()
            .AddScoped<IMarketplace, TikTokMarketplace>()
            .AddScoped<IMarketplaceRepository, MarketplaceRepository>()
            .AddSingleton(new CarrierRules(carriers.Simulator is not null))
            .AddSingleton<GhnPlaces>()
            .AddScoped<ICarrier, GhnCarrier>()
            .AddScoped<ICarrier, GhtkCarrier>()
            .AddSingleton(new WebLinks(webUrl))
            .AddOrdersApplication()
            .AddEndpoints(Presentation.AssemblyReference.Assembly)
            .AddScoped<IOrderRepository, OrderRepository>()
            .AddScoped<ICustomerRepository, CustomerRepository>()
            .AddScoped<ICustomerGroupRepository, CustomerGroupRepository>()
            .AddScoped<IReturnRepository, ReturnRepository>()
            .AddScoped<IOnlineOrderRepository, OnlineOrderRepository>()
            .AddScoped<ISaveStep, CustomerNews>()
            .AddScoped<ISaveStep, SaleNews>()
            .AddScoped<IOfflineRepository, OfflineRepository>()
            .AddScoped<ITabRepository, TabRepository>()
            .AddScoped<ITableRepository, TableRepository>()
            .AddScoped<IRepairRepository, RepairRepository>()
            .AddHttpContextAccessor()
            .AddSingleton(new VisitorCookieRules(allowHttpCookies))
            .AddSingleton(sampleCustomer)
            .AddScoped<IVisitorCookie, VisitorCookie>()
            .AddScoped<IShopAccountRepository, ShopAccountRepository>()
            .AddScoped<IReviewRepository, ReviewRepository>()
            .AddScoped<IMadeTicketRepository, MadeTicketRepository>()
            .AddScoped(typeof(Answer<>))
            .AddHostedService<OrderWorkerService>();
    }
}
