using AnyShop.Common.Infrastructure.Data;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace AnyShop.Api.Extensions;

/// <summary>Tells a load balancer whether this server can work. It says nothing else, because everybody can ask.</summary>
internal static class HealthExtensions
{
    public static void AddHealth(this IServiceCollection services)
    {
        services.AddSingleton<DatabaseCheck>();
        services.AddHealthChecks().AddCheck<DatabaseCheck>("database");
    }

    /// <summary>It has no limit: a load balancer that is refused takes the server away from all visitors.</summary>
    public static void MapHealth(this WebApplication app) => app.MapHealthChecks("/api/health").WithMetadata(new HttpMethodMetadata(["GET", "HEAD", "OPTIONS"])).AllowAnonymous();

    /// <summary>Asks the database at most once in two seconds, so nobody can keep it busy with this question.</summary>
    private sealed class DatabaseCheck(SideConnections connections, TimeProvider clock) : IHealthCheck
    {
        private static readonly TimeSpan Fresh = TimeSpan.FromSeconds(2);
        private static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);
        private readonly Lock _lock = new();
        private Task<bool> _answer = Task.FromResult(false);
        private DateTimeOffset _askedAt;

        public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
        {
            Task<bool> answer;
            lock (_lock)
            {
                if (_answer.IsCompleted && clock.GetUtcNow() - _askedAt > Fresh)
                {
                    (_answer, _askedAt) = (AskAsync(), clock.GetUtcNow());
                }

                answer = _answer;
            }

            return await answer.WaitAsync(cancellationToken) ? HealthCheckResult.Healthy() : HealthCheckResult.Unhealthy();
        }

        private async Task<bool> AskAsync()
        {
            using var late = new CancellationTokenSource(Patience);
            await using var db = connections.Open();
            try
            {
                return await db.Database.CanConnectAsync(late.Token);
            }
            catch (OperationCanceledException)
            {
                return false;
            }
        }
    }
}
