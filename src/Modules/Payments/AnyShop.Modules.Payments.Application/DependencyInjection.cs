using System.Reflection;
using AnyShop.Common.Application;
using AnyShop.Modules.Accounting.Contracts;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Payments.Application.Gateways;
using AnyShop.Modules.Payments.Application.GiftCards;
using AnyShop.Modules.Payments.Application.Reports;
using AnyShop.Modules.Inventory.Contracts;
using AnyShop.Modules.Payments.Application.CashShifts;
using AnyShop.Modules.Payments.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.Modules.Payments.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddPaymentsApplication(this IServiceCollection services) =>
        services
            .AddHandlers(typeof(DependencyInjection).Assembly)
            .AddScoped<IBookSource, MoneyBook>()
            .AddScoped<ILocationUse, OpenShifts>()
            .AddScoped<IDrawers, Drawers>()
            .AddScoped<DailyRefunds>()
            .AddScoped<IPayments, PaymentService>()
            .AddScoped<IAccountFigures, PaidOut>()
            .AddScoped<ITransferRefunds, TransferRefunds>()
            .AddScoped<OriginalSource>()
            .AddScoped<ShiftFinder>()
            .AddScoped<GiftCardDesk>()
            .AddScoped<IOpenDebts, GiftCardDebt>()
            .AddScoped<IOpenGiftCards, GiftCardDebt>()
            .AddScoped<IDeliveryCash, DeliveryCash>()
            .AddScoped<GatewayAccounts>()
            .AddScoped<GatewayPayments>()
            .AddScoped<IGatewayPayments>(provider => provider.GetRequiredService<GatewayPayments>())
            .AddScoped<ISensitiveSetting, GatewaySetupChange>();
}
