using AnyShop.Modules.Orders.Application.Marketplaces;
using AnyShop.Modules.Orders.Application.Reviews;
using AnyShop.Modules.Orders.Application.Accounts;
using AnyShop.Modules.Catalog.Contracts;
using System.Reflection;
using AnyShop.Common.Application;
using AnyShop.Common.Application.Outbox;
using AnyShop.Modules.Accounting.Contracts;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Orders.Application.CounterSales;
using AnyShop.Modules.Orders.Application.Customers;
using AnyShop.Modules.Orders.Application.Offline;
using AnyShop.Modules.Orders.Application.Online;
using AnyShop.Modules.Orders.Application.Online.Carriers;
using AnyShop.Modules.Orders.Application.Online.Carriers.Bookings;
using AnyShop.Modules.Orders.Application.Online.Courier;
using AnyShop.Modules.Orders.Application.Online.Messages;
using AnyShop.Modules.Orders.Application.Online.QuoteCart;
using AnyShop.Modules.Orders.Application.Online.RemoveContact;
using AnyShop.Modules.Orders.Application.Online.WhereIsIt;
using AnyShop.Modules.Orders.Application.Making;
using AnyShop.Modules.Orders.Application.Orders;
using AnyShop.Modules.Orders.Application.Orders.GetOrder;
using AnyShop.Modules.Orders.Application.Repairs;
using AnyShop.Modules.Orders.Application.Reports;
using AnyShop.Modules.Orders.Application.Returns;
using AnyShop.Modules.Orders.Application.Rules;
using AnyShop.Modules.Orders.Application.Tables;
using AnyShop.Modules.Orders.Application.Tabs;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.Modules.Orders.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddOrdersApplication(this IServiceCollection services)
    {
        foreach (var setting in OrderSettings.All.Concat(WebShop.Settings).Concat(CustomerMail.Settings))
        {
            services.AddSingleton(setting);
        }

        return services
            .AddHandlers(typeof(DependencyInjection).Assembly)
            .AddScoped<IConfigurationSection, RulesSection>()
            .AddScoped<RuleText>()
            .AddScoped<ShopRules>()
            .AddScoped<IBookSource, SalesBook>()
            .AddScoped<IOrderNames, SalesBook>()
            .AddScoped<ISoldGoods, SoldGoods>()
            .AddScoped<ILocationUse, OpenWork>()
            .AddScoped<CounterSeller>()
            .AddScoped<CounterPayments>()
            .AddScoped<PointsDesk>()
            .AddScoped<AccountDesk>()
            .AddScoped<ReviewDesk>()
            .AddScoped<IProductRatings, ReviewDesk>()
            .AddScoped<PriceGroups>()
            .AddScoped<IPriceGroups>(provider => provider.GetRequiredService<PriceGroups>())
            .AddScoped<TabDesk>()
            .AddScoped<TableDesk>()
            .AddScoped<RepairDesk>()
            .AddScoped<RepairForgetter>()
            .AddScoped<IOpenRepairs, OpenRepairs>()
            .AddScoped<MakingList>()
            .AddScoped<ReturnDesk>()
            .AddScoped<OfflineBooks>()
            .AddScoped<OnlineSeller>()
            .AddScoped<OrderPlacer>()
            .AddScoped<IOutboxHandler, CustomerMessenger>()
            .AddSingleton<MailLane>()
            .AddSingleton<IOutboxGate>(provider => provider.GetRequiredService<MailLane>())
            .AddScoped<CartQuoter>()
            .AddScoped<CouponGuesses>()
            .AddScoped<DeliveryDates>()
            .AddScoped<MarketplaceAccounts>()
            .AddScoped<MarketplaceDesk>()
            .AddScoped<MarketplaceOrders>()
            .AddScoped<IOutboxHandler, MarketplaceSync>()
            .AddScoped<CarrierAccounts>()
            .AddScoped<CarrierDoor>()
            .AddScoped<DeliveryQuotes>()
            .AddScoped<BookingDesk>()
            .AddScoped<IOutboxHandler, CarrierBookingWorker>()
            .AddScoped<DeliveryReporter>()
            .AddScoped<DeliveryMaps>()
            .AddScoped<OwnDeliveries>()
            .AddScoped<Positions>()
            .AddScoped<OnlineDesk>()
            .AddScoped<OnlineOrderReader>()
            .AddScoped<OrderDebt>()
            .AddSingleton<PhoneGuesses>()
            .AddScoped<OnlinePayments>()
            .AddScoped<IOutboxHandler, GatewayPaymentWorker>()
            .AddScoped<IOutboxHandler, GatewayRefundWorker>()
            .AddScoped<OwedCash>()
            .AddScoped<IOrderWorker, OrderWorker>()
            .AddScoped<IOtherActors, CarrierNames>()
            .AddScoped<CustomerDesk>()
            .AddScoped<IOpenDebts, CustomerDebts>()
            .AddScoped<ContactRemover>()
            .AddScoped<ISaleHistory, SaleHistory>()
            .AddScoped<IShopActivity, ShopActivity>()
            .AddScoped<IAccountFigures, ShopActivity>()
            .AddScoped<IOutboxGate, RefundGate>()
            .AddScoped<IStartupTask, OrderCurrencyCheck>();
    }
}
