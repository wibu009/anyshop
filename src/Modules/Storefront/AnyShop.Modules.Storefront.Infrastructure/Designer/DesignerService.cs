using AnyShop.Modules.Storefront.Application.Designer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace AnyShop.Modules.Storefront.Infrastructure.Designer;

/// <summary>Looks for wishes as long as the application runs. One after the other, because a shop has few people who design.</summary>
internal sealed partial class DesignerService(IServiceScopeFactory scopes, ILogger<DesignerService> logger) : BackgroundService
{
    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(3);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<IDesignerWork>().DoNextAsync(stoppingToken);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                // The database may be away for a moment. The wishes are still there the next time.
                LogFailed(e);
            }
            catch (OperationCanceledException)
            {
                // The application stops, or a request took too long.
            }

            await Task.Delay(Pause, stoppingToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    [LoggerMessage(LogLevel.Error, "The AI designer failed and will try again")]
    private partial void LogFailed(Exception e);
}
