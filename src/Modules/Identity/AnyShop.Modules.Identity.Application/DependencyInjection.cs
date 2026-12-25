using System.Reflection;
using AnyShop.Common.Application;
using AnyShop.Common.Application.Access;
using AnyShop.Modules.Identity.Application.Accounts;
using AnyShop.Modules.Identity.Application.Auditing;
using AnyShop.Modules.Identity.Application.Authenticators;
using AnyShop.Modules.Identity.Application.Security;
using AnyShop.Modules.Identity.Application.Sessions;
using AnyShop.Modules.Identity.Application.Staff;
using AnyShop.Modules.Identity.Application.Users;
using AnyShop.Modules.Identity.Application.Workers;
using AnyShop.Modules.Identity.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.Modules.Identity.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddIdentityApplication(this IServiceCollection services) =>
        services
            .AddHandlers(typeof(DependencyInjection).Assembly)
            .AddScoped<IActorNames, ActorNames>()
            .AddScoped<IAuditLog, AuditLog>()
            .AddScoped<IRefundLimit, RefundLimit>()
            .AddScoped<IPayoutAccount, PayoutAccountReader>()
            .AddScoped<IColleagues, Colleagues>()
            .AddScoped<PasswordCheck>()
            .AddScoped<SecondStep>()
            .AddScoped<SessionDesk>()
            .AddScoped<OwnAccount>()
            .AddScoped<IOwnerRecovery, OwnerRecovery>()
            .AddSingleton<EmergencyMemory>()
            .AddScoped<IEmergency, Emergency>()
            .AddScoped<SecurityMessages>()
            .AddScoped<IOwnerMessages, SecurityMessages>()
            .AddScoped<AuditCopier>()
            .AddScoped<UnusualWork>()
            .AddScoped<WorkMeter>()
            .AddScoped<IWorkMeter>(provider => provider.GetRequiredService<WorkMeter>())
            .AddScoped<IWorkerGate>(provider => provider.GetRequiredService<WorkMeter>())
            .AddScoped<SensitiveChanges>()
            .AddScoped<ISensitiveSettings>(provider => provider.GetRequiredService<SensitiveChanges>())
            .AddScoped<ISecurityWorker, SecurityWorker>()
            .AddScoped<StaffInput>()
            .AddScoped<StaffDesk>()
            .AddScoped<IStartupTask, AccountSeeder>();
}
