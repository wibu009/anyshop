using AnyShop.Modules.Identity.Application.Security;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace AnyShop.Modules.Identity.Infrastructure.Auditing;

/// <summary>Sends the audit log outside. Apart from the security worker, because a slow server must not keep a warning waiting.</summary>
internal sealed partial class AuditCopyService(IServiceScopeFactory scopes, AuditCopySettings settings, ILogger<AuditCopyService> logger) : BackgroundService
{
    private static readonly TimeSpan Pause = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (settings.SendTo is null)
        {
            return;
        }

        using var timer = new PeriodicTimer(Pause);
        try
        {
            do
            {
                try
                {
                    await SendAsync(stoppingToken);
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    // The database may be away for a moment. The entries are there, so nothing is lost.
                    LogFailed(e);
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The application stops.
        }
    }

    private async Task SendAsync(CancellationToken ct)
    {
        var hasMore = true;
        while (hasMore)
        {
            await using var scope = scopes.CreateAsyncScope();
            hasMore = await scope.ServiceProvider.GetRequiredService<ISecurityWorker>().CopyAuditLogAsync(ct);
        }
    }

    [LoggerMessage(LogLevel.Error, "The audit log could not be sent and will be sent again")]
    private partial void LogFailed(Exception e);
}
