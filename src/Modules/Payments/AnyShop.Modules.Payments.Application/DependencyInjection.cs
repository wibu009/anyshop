using AnyShop.Modules.Payments.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.Modules.Payments.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddPaymentsApplication(this IServiceCollection services) =>
        services.AddScoped<IPayments, PaymentService>();
}
