using AnyShop.Modules.Identity.Application.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace AnyShop.Modules.Identity.Infrastructure.Security;

/// <summary>Runs the security worker in the background for as long as the application runs.</summary>
internal sealed partial class SecurityWorkerService(IServiceScopeFactory scopes, ILogger<SecurityWorkerService> logger) : BackgroundService
{
    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RunAsync(stoppingToken);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                // The database may be away for a moment. The work is saved there, so nothing is lost.
                LogFailed(e);
            }

            try
            {
                await Task.Delay(Pause, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    private async Task RunAsync(CancellationToken ct)
    {
        await using (var scope = scopes.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<ISecurityWorker>().ApplyDueChangesAsync(ct);
        }

        var hasMore = true;
        while (hasMore)
        {
            await using var scope = scopes.CreateAsyncScope();
            hasMore = await scope.ServiceProvider.GetRequiredService<ISecurityWorker>().SendNextMessageAsync(ct);
        }
    }

    [LoggerMessage(LogLevel.Error, "The security worker failed and will try again")]
    private partial void LogFailed(Exception e);
}
