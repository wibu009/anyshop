using System.Reflection;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Modules.Payments.Application;
using AnyShop.Modules.Payments.Domain;
using AnyShop.Modules.Payments.Domain.CashShifts;
using AnyShop.Modules.Payments.Infrastructure.CashShifts;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.Modules.Payments.Infrastructure;

public static class PaymentsModule
{
    public static IServiceCollection AddPaymentsModule(this IServiceCollection services) =>
        services
            .AddPaymentsApplication()
            .AddEndpoints(Presentation.AssemblyReference.Assembly)
            .AddScoped<ICashShiftRepository, CashShiftRepository>()
            .AddScoped<ITransferRefundRepository, TransferRefundRepository>()
            .AddScoped<IDeliverySettlementRepository, DeliverySettlementRepository>()
            .AddScoped<IPaymentRepository, PaymentRepository>();
}
