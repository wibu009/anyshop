using System.Diagnostics;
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

    private static readonly TimeSpan BetweenCleanings = TimeSpan.FromHours(1);
    private static readonly TimeSpan BetweenCopies = TimeSpan.FromMinutes(1);
    private readonly Stopwatch _sinceCleaning = new();
    private readonly Stopwatch _sinceCopy = new();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            // Apart from each other, so a change that fails never keeps a warning from being sent.
            await TryAsync(SendMessagesAsync, stoppingToken);
            await TryAsync(ApplyChangesAsync, stoppingToken);
            await NowAndThenAsync(_sinceCopy, BetweenCopies, CopyAuditLogAsync, stoppingToken);
            await NowAndThenAsync(_sinceCleaning, BetweenCleanings, ForgetOldSessionsAsync, stoppingToken);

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

    private async Task NowAndThenAsync(Stopwatch since, TimeSpan pause, Func<CancellationToken, Task> work, CancellationToken ct)
    {
        if (!since.IsRunning || since.Elapsed > pause)
        {
            since.Restart();
            await TryAsync(work, ct);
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

    private async Task CopyAuditLogAsync(CancellationToken ct)
    {
        // At most a few parts in a row, so a long log at the beginning does not keep warnings waiting.
        var hasMore = true;
        for (var part = 0; hasMore && part < 10; part++)
        {
            await using var scope = scopes.CreateAsyncScope();
            hasMore = await scope.ServiceProvider.GetRequiredService<ISecurityWorker>().CopyAuditLogAsync(ct);
        }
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
