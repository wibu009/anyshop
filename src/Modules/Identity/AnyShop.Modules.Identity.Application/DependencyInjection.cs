using AnyShop.Common.Application;
using AnyShop.Modules.Identity.Application.Accounts;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Identity.Application.Auditing;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.Modules.Identity.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddIdentityApplication(this IServiceCollection services) =>
        services
            .AddHandlers(typeof(DependencyInjection).Assembly)
            .AddScoped<IActorNames, ActorNames>()
            .AddScoped<IAuditLog, AuditLog>()
            .AddScoped<IStartupTask, AccountSeeder>();
}
