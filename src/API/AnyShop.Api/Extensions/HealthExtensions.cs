using AnyShop.Common.Infrastructure.Data;
using AnyShop.Common.Presentation.Endpoints;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace AnyShop.Api.Extensions;

/// <summary>Tells a load balancer whether this server can work. It says nothing else, because everybody can ask.</summary>
internal static class HealthExtensions
{
    public static void AddHealth(this IServiceCollection services) => services.AddHealthChecks().AddCheck<DatabaseCheck>("database", timeout: TimeSpan.FromSeconds(5));

    public static void MapHealth(this WebApplication app) => app.MapHealthChecks("/api/health").WithMetadata(new HttpMethodMetadata(["GET"])).AllowAnonymous().RequireRateLimiting(RateLimits.Read);

    private sealed class DatabaseCheck(AnyShopDbContext db) : IHealthCheck
    {
        public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default) =>
            await db.Database.CanConnectAsync(cancellationToken) ? HealthCheckResult.Healthy() : HealthCheckResult.Unhealthy();
    }
}
