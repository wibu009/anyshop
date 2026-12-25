using AnyShop.Common.Application.Access;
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

    private static readonly TimeSpan BetweenLooks = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan BetweenCleanings = TimeSpan.FromHours(1);

    protected override Task ExecuteAsync(CancellationToken stoppingToken) => Task.WhenAll(
        RepeatAsync(Pause, async () =>
        {
            // Apart from each other, so a change that fails never keeps a warning from being sent.
            await TryAsync(SendMessagesAsync, stoppingToken);
            await TryAsync(ApplyChangesAsync, stoppingToken);
        }, stoppingToken),
        // On its own, because a slow mail server must not keep this server from knowing that the shop is stopped.
        RepeatAsync(Pause, () => TryAsync(LookAtEmergencyAsync, stoppingToken), stoppingToken),
        RepeatAsync(BetweenLooks, () => TryAsync(LookForUnusualAsync, stoppingToken), stoppingToken),
        RepeatAsync(BetweenCleanings, () => TryAsync(ForgetOldSessionsAsync, stoppingToken), stoppingToken));

    private static async Task RepeatAsync(TimeSpan pause, Func<Task> work, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            await work();
            try
            {
                await Task.Delay(pause, ct);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    private async Task TryAsync(Func<CancellationToken, Task> work, CancellationToken ct)
    {
        try
        {
            await work(ct);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            // The database may be away for a moment. The work is saved there, so nothing is lost.
            LogFailed(e);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // The application stops.
        }
    }

    private async Task ApplyChangesAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ISecurityWorker>().ApplyDueChangesAsync(ct);
    }

    private async Task ForgetOldSessionsAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ISecurityWorker>().ForgetOldSessionsAsync(ct);
    }

    private async Task LookAtEmergencyAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IEmergency>().IsStoppedAsync(ct);
    }

    private async Task LookForUnusualAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ISecurityWorker>().LookForUnusualAsync(ct);
    }

    private async Task SendMessagesAsync(CancellationToken ct)
    {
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
