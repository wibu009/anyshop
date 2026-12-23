using AnyShop.Common.Application;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Modules.Identity.Application;
using AnyShop.Modules.Identity.Application.Abstractions;
using AnyShop.Modules.Identity.Application.Accounts;
using AnyShop.Modules.Identity.Domain.Users;
using AnyShop.Modules.Identity.Infrastructure.Authentication;
using AnyShop.Modules.Identity.Infrastructure.Users;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Identity.Domain.Assistants;
using AnyShop.Modules.Identity.Domain.Auditing;
using AnyShop.Modules.Identity.Infrastructure.Assistants;
using AnyShop.Modules.Identity.Infrastructure.Auditing;
using Microsoft.AspNetCore.Authentication;

namespace AnyShop.Modules.Identity.Infrastructure;

public static class IdentityModule
{
    public static IServiceCollection AddIdentityModule(
        this IServiceCollection services, IdentitySettings settings, bool allowHttpCookies)
    {
        services.AddCookieSessions(settings, allowHttpCookies);
        services.AddAuthentication().AddScheme<AuthenticationSchemeOptions, AiAssistantKeyHandler>(AccessPolicies.AiAssistantScheme, configureOptions: null);
        return services
            .AddIdentityApplication()
            .AddEndpoints(Presentation.AssemblyReference.Assembly)
            .AddSingleton(settings)
            .AddHttpContextAccessor()
            .AddSingleton<IPasswordHasher, PasswordHasher>()
            .AddScoped<IUserRepository, UserRepository>()
            .AddScoped<IAiAssistantRepository, AiAssistantRepository>()
            .AddScoped<IAuditRepository, AuditRepository>()
            .AddScoped<ICurrentActor, CurrentActor>()
            .AddScoped<IUserSession, CookieSession>();
    }
}
