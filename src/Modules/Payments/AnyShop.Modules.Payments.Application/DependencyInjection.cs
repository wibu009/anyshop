using System.Reflection;
using AnyShop.Common.Application;
using AnyShop.Modules.Payments.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.Modules.Payments.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddPaymentsApplication(this IServiceCollection services) =>
        services
            .AddHandlers(typeof(DependencyInjection).Assembly)
            .AddScoped<IPayments, PaymentService>();
}
