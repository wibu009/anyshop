using System.Security.Claims;
using AnyShop.Shared;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.Modules.Identity;

public sealed record SignInRequest(string? Email, string? Password);
public sealed record UserResponse(Guid Id, string Email, string Type);

/// <summary>An actor as shown to people.</summary>
public sealed record ActorResponse(string Type, string Name, string? OnBehalfOf);

public interface IActorNames
{
    Task<Func<Actor, ActorResponse>> LoadAsync(IEnumerable<Actor> actors, CancellationToken ct);
}

public static class IdentityModule
{
    private const string ActorTypeClaim = "actor_type";

    public static IServiceCollection AddIdentity(
        this IServiceCollection services, IdentitySettings settings, bool allowHttpCookies)
    {
        services.AddSingleton(settings);
        services.AddHttpContextAccessor();
        services.AddScoped<AccountSeeder>();
        services.AddScoped<ICurrentActor, CurrentActor>();
        services.AddScoped<IActorNames, ActorNames>();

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
                var db = context.HttpContext.RequestServices.GetRequiredService<AnyShopDbContext>();
                var id = GetUserId(context.Principal);
                var user = await db.Set<User>().AsNoTracking().SingleOrDefaultAsync(u => u.Id == id);
                if (user is null || !MayUse(user, settings))
                {
                    context.RejectPrincipal();
                }
            };
        });

        // Everything needs a sign-in unless it says otherwise.
        services.AddAuthorizationBuilder().SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        return services;
    }

    public static void MapIdentity(this IEndpointRouteBuilder api)
    {
        api.MapPost("/auth/sign-in", SignInAsync).AllowAnonymous();
        api.MapPost("/auth/sign-out", async (HttpContext context) =>
        {
            await context.SignOutAsync();
            return Results.NoContent();
        }).AllowAnonymous();
        api.MapGet("/auth/me", async (ClaimsPrincipal principal, AnyShopDbContext db, CancellationToken ct) =>
        {
            var id = GetUserId(principal);
            return ToResponse(await db.Set<User>().SingleAsync(u => u.Id == id, ct));
        });
    }

    private static async Task<IResult> SignInAsync(
        SignInRequest request, HttpContext context, AnyShopDbContext db, IdentitySettings settings, CancellationToken ct)
    {
        var email = User.NormalizeEmail(request.Email);
        var user = await db.Set<User>().AsNoTracking().SingleOrDefaultAsync(u => u.Email == email, ct);
        var passwordOk = Passwords.Verify(user?.PasswordHash, request.Password ?? "");
        if (user is null || !passwordOk || !MayUse(user, settings))
        {
            throw new RuleException("sign_in_failed", "The email or password is wrong.", StatusCodes.Status400BadRequest);
        }

        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ActorTypeClaim, user.Type.ToString()),
        ], CookieAuthenticationDefaults.AuthenticationScheme);
        await context.SignInAsync(new ClaimsPrincipal(identity));
        return Results.Ok(ToResponse(user));
    }

    private static bool MayUse(User user, IdentitySettings settings) => !user.IsSample || settings.AiAgentAccounts;

    private static UserResponse ToResponse(User user) => new(user.Id, user.Email, user.Type.ToString());

    private static Guid? GetUserId(ClaimsPrincipal? principal) =>
        Guid.TryParse(principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    private sealed class CurrentActor(IHttpContextAccessor accessor) : ICurrentActor
    {
        public Actor Get()
        {
            var principal = accessor.HttpContext?.User;
            return GetUserId(principal) is { } id && Enum.TryParse<ActorType>(principal!.FindFirstValue(ActorTypeClaim), out var type)
                ? new Actor(type, id, OnBehalfOfId: null)
                : throw new InvalidOperationException("Nobody is signed in, so there is no actor to record.");
        }
    }

    private sealed class ActorNames(AnyShopDbContext db) : IActorNames
    {
        public async Task<Func<Actor, ActorResponse>> LoadAsync(IEnumerable<Actor> actors, CancellationToken ct)
        {
            var ids = actors.SelectMany(a => new[] { a.Id, a.OnBehalfOfId ?? a.Id }).Distinct().ToList();
            var emails = await db.Set<User>().Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Email, ct);
            string Name(Guid id) => emails.GetValueOrDefault(id, "Unknown account");
            return actor => new ActorResponse(actor.Type.ToString(), Name(actor.Id),
                actor.OnBehalfOfId is { } person ? Name(person) : null);
        }
    }
}
