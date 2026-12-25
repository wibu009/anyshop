using AnyShop.Modules.Identity.Domain.Sessions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.Modules.Identity.Infrastructure.Authentication;

internal static class CookieAuthentication
{
    public static void AddCookieSessions(this IServiceCollection services, bool allowHttpCookies)
    {
        services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
        {
            options.Cookie.Name = "anyshop";
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.Cookie.SecurePolicy = allowHttpCookies ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
            options.ExpireTimeSpan = Session.Idle;
            options.Events.OnRedirectToLogin = context =>
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            };
            options.Events.OnValidatePrincipal = async context =>
            {
                // Checked on every request, so a session ends as soon as its account stops being allowed.
                var loader = context.HttpContext.RequestServices.GetRequiredService<AccessLoader>();
                if (await loader.LoadAsync(context.Principal, context.HttpContext.GetAddress(), context.HttpContext.RequestAborted) is { } access)
                {
                    context.HttpContext.Features.Set(access);
                }
                else
                {
                    context.RejectPrincipal();
                }
            };
        });

        // Everything needs a sign-in unless it says otherwise.
        services.AddAuthorizationBuilder().SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
    }
}
