using System.Reflection;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Modules.Payments.Application;
using AnyShop.Modules.Payments.Domain;
using AnyShop.Modules.Payments.Application.Gateways;
using AnyShop.Modules.Payments.Domain.CashShifts;
using AnyShop.Modules.Payments.Domain.Gateways;
using AnyShop.Modules.Payments.Domain.GiftCards;
using AnyShop.Modules.Payments.Infrastructure.CashShifts;
using AnyShop.Modules.Payments.Infrastructure.Gateways;
using AnyShop.Modules.Payments.Infrastructure.GiftCards;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.Modules.Payments.Infrastructure;

public static class PaymentsModule
{
    /// <param name="webUrl">Where the web app runs. Customers come back to it after paying.</param>
    public static IServiceCollection AddPaymentsModule(this IServiceCollection services, VnpayOptions vnpay, Uri webUrl)
    {
        services.AddHttpClient<IPaymentGateway, VnpayGateway>(http => http.Timeout = TimeSpan.FromSeconds(20))
            // An address that is not in the configuration of the server is never called, also not by a redirect.
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false });
        return services
            .AddSingleton(vnpay)
            .AddSingleton(new GatewayRules(vnpay.Simulator is not null, webUrl))
            .AddPaymentsApplication()
            .AddEndpoints(Presentation.AssemblyReference.Assembly)
            .AddScoped<ICashShiftRepository, CashShiftRepository>()
            .AddScoped<ITransferRefundRepository, TransferRefundRepository>()
            .AddScoped<IDeliverySettlementRepository, DeliverySettlementRepository>()
            .AddScoped<IGatewayRepository, GatewayRepository>()
            .AddScoped<IGiftCardRepository, GiftCardRepository>()
            .AddScoped<IPaymentRepository, PaymentRepository>();
    }
}
