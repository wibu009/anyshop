using AnyShop.Modules.Storefront.Application.Designer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace AnyShop.Modules.Storefront.Infrastructure.Designer;

/// <summary>Looks for wishes as long as the application runs. Every AI employee does one after the other, and all of them work side by side.</summary>
internal sealed partial class DesignerService(IServiceScopeFactory scopes, ILogger<DesignerService> logger) : BackgroundService
{
    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(3);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var working = new Dictionary<Guid, Task>();
        while (!stoppingToken.IsCancellationRequested)
        {
            await TryAsync(async work =>
            {
                foreach (var id in (await work.GetTeamAsync(stoppingToken)).Where(id => !working.TryGetValue(id, out var task) || task.IsCompleted))
                {
                    working[id] = TryAsync(own => own.DoNextAsync(id, stoppingToken));
                }
            });
            await Task.Delay(Pause, stoppingToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }

        // Everybody says that their wish is free again.
        await Task.WhenAll(working.Values);
    }

    private async Task TryAsync(Func<IDesignerWork, Task> work)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await work(scope.ServiceProvider.GetRequiredService<IDesignerWork>());
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            // The database may be away for a moment. The wishes are still there the next time.
            LogFailed(e);
        }
        catch (OperationCanceledException)
        {
            // The application stops.
        }
    }

    [LoggerMessage(LogLevel.Error, "An AI employee failed and will try again")]
    private partial void LogFailed(Exception e);
}
