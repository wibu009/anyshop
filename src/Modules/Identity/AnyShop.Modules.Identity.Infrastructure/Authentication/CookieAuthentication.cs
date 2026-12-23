using AnyShop.Common.Application.Data;
using AnyShop.Modules.Identity.Application.Accounts;
using AnyShop.Modules.Identity.Domain.Users;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.Modules.Identity.Infrastructure.Authentication;

internal static class CookieAuthentication
{
    public static void AddCookieSessions(this IServiceCollection services, IdentitySettings settings, bool allowHttpCookies)
    {
        services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
        {
            options.Cookie.Name = "anyshop";
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.Cookie.SecurePolicy = allowHttpCookies ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
            options.ExpireTimeSpan = TimeSpan.FromHours(12);
            options.Events.OnRedirectToLogin = context =>
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            };
            options.Events.OnValidatePrincipal = async context =>
            {
                // Checked on every request, so a session ends as soon as its account stops being allowed.
                var db = context.HttpContext.RequestServices.GetRequiredService<IReadDb>();
                var id = context.Principal.GetUserId();
                var isSample = await db.Query<User>().Where(u => u.Id == id).Select(u => (bool?)u.IsSample).SingleOrDefaultAsync();
                if (isSample is null || !settings.Allows(isSample.Value))
                {
                    context.RejectPrincipal();
                }
            };
        });

        // Everything needs a sign-in unless it says otherwise.
        services.AddAuthorizationBuilder().SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
    }
}
