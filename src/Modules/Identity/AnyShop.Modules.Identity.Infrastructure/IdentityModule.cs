using System.Reflection;
using AnyShop.Common.Application;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Modules.Identity.Application;
using AnyShop.Modules.Identity.Application.Abstractions;
using AnyShop.Modules.Identity.Application.Accounts;
using AnyShop.Modules.Identity.Application.Auditing;
using AnyShop.Modules.Identity.Application.Security;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Identity.Domain.Assistants;
using AnyShop.Modules.Identity.Domain.Auditing;
using AnyShop.Modules.Identity.Domain.Authenticators;
using AnyShop.Modules.Identity.Domain.Passkeys;
using AnyShop.Modules.Identity.Domain.Roles;
using AnyShop.Modules.Identity.Domain.Security;
using AnyShop.Modules.Identity.Domain.Sessions;
using AnyShop.Modules.Identity.Domain.Users;
using AnyShop.Modules.Identity.Domain.Workers;
using AnyShop.Modules.Identity.Infrastructure.Assistants;
using AnyShop.Modules.Identity.Infrastructure.Auditing;
using AnyShop.Modules.Identity.Infrastructure.Authentication;
using AnyShop.Modules.Identity.Infrastructure.Authenticators;
using AnyShop.Modules.Identity.Infrastructure.Passkeys;
using AnyShop.Modules.Identity.Infrastructure.Roles;
using AnyShop.Modules.Identity.Infrastructure.Security;
using AnyShop.Modules.Identity.Infrastructure.Sessions;
using AnyShop.Modules.Identity.Infrastructure.Users;
using AnyShop.Modules.Identity.Infrastructure.Workers;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace AnyShop.Modules.Identity.Infrastructure;

public static class IdentityModule
{
    /// <param name="webUrl">Where the web app runs. Passkeys only work for this address, and links in messages lead to it.</param>
    public static IServiceCollection AddIdentityModule(
        this IServiceCollection services, IdentitySettings settings, MailSettings mail, Uri webUrl, AuditCopySettings auditCopy, bool allowHttpCookies)
    {

        services.AddCookieSessions(allowHttpCookies);
        services.AddAuthentication().AddScheme<AuthenticationSchemeOptions, AiAssistantKeyHandler>(AccessPolicies.AiAssistantScheme, configureOptions: null)
            .AddScheme<AuthenticationSchemeOptions, AiWorkerKeyHandler>(AccessPolicies.AiWorkerScheme, configureOptions: null);
        services.AddAuthorizationBuilder().AddPolicy(AccessPolicies.AiWorker, policy => policy
            .AddAuthenticationSchemes(AccessPolicies.AiWorkerScheme).RequireAuthenticatedUser());
        services.AddIdentityCore<User>().AddUserStore<PasskeyStore>();
        services.Configure<IdentityPasskeyOptions>(options =>
        {
            options.ServerDomain = webUrl.Host;
            options.UserVerificationRequirement = "required";
            options.ResidentKeyRequirement = "required";
            var origin = webUrl.GetLeftPart(UriPartial.Authority);
            options.ValidateOrigin = context => ValueTask.FromResult(!context.CrossOrigin && context.Origin == origin);
        });
        // A redirect could lead the key somewhere else, and an address with a secret must not be in the log.
        services.AddHttpClient<IAuditStorage, HttpAuditStorage>(http => http.Timeout = TimeSpan.FromSeconds(20))
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false }).RemoveAllLoggers();
        return services
            .AddIdentityApplication()
            .AddEndpoints(Presentation.AssemblyReference.Assembly)
            .AddSingleton(settings)
            .AddSingleton(mail)
            .AddSingleton(auditCopy)
            .AddSingleton(new SecurityLinks(webUrl))
            .AddHttpContextAccessor()
            .AddSingleton<IPasswordHasher, PasswordHasher>()
            .AddSingleton<EmailChannel>()
            .AddSingleton<IMessageChannel>(provider => provider.GetRequiredService<EmailChannel>())
            .AddSingleton<IMail>(provider => provider.GetRequiredService<EmailChannel>())
            .AddSingleton<ChallengeStore>()
            .AddScoped<IPasskeyHandler<User>, PasskeyHandler<User>>()
            .AddScoped<IPasskeys, WebAuthnPasskeys>()
            .AddScoped<IUserRepository, UserRepository>()
            .AddScoped<IRoleRepository, RoleRepository>()
            .AddScoped<IPasskeyRepository, PasskeyRepository>()
            .AddScoped<IAuthenticatorRepository, AuthenticatorRepository>()
            .AddScoped<ISessionRepository, SessionRepository>()
            .AddScoped<ISecurityRepository, SecurityRepository>()
            .AddScoped<INotificationQueue, SecurityRepository>()
            .AddScoped<IAiAssistantRepository, AiAssistantRepository>()
            .AddScoped<IAiWorkerRepository, AiWorkerRepository>()
            .AddScoped<IBuiltInWorkers, BuiltInWorkers>()
            .AddScoped<IAuditRepository, AuditRepository>()
            .AddScoped<IAuditCopyRepository, AuditCopyRepository>()
            .AddScoped<AccessLoader>()
            .AddScoped<ICurrentAccess, CurrentAccess>()
            .AddScoped<ICurrentActor, CurrentActor>()
            .AddScoped<IUserSession, CookieSession>()
            .AddHostedService<AuditCopyService>()
            .AddHostedService<SecurityWorkerService>();
    }
}
