using AnyShop.Modules.Payments.Application;
using AnyShop.Modules.Payments.Domain;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.Modules.Payments.Infrastructure;

public static class PaymentsModule
{
    public static IServiceCollection AddPaymentsModule(this IServiceCollection services) =>
        services
            .AddPaymentsApplication()
            .AddScoped<IPaymentRepository, PaymentRepository>();
}
