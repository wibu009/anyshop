using AnyShop.Modules.Orders.Application.Online;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace AnyShop.Modules.Orders.Infrastructure.Online;

/// <summary>Lets unpaid orders, old positions and old requests of tables expire for as long as the application runs.</summary>
internal sealed partial class OrderWorkerService(IServiceScopeFactory scopes, ILogger<OrderWorkerService> logger) : BackgroundService
{
    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Pause);
        do
        {
            await TryAsync(worker => worker.ForgetPositionsAsync(stoppingToken));
            await TryAsync(worker => worker.ForgetGuestRequestsAsync(stoppingToken));
            IReadOnlyList<Guid> expired = [];
            await TryAsync(async worker => expired = await worker.GetExpiredAsync(stoppingToken));
            foreach (var orderId in expired)
            {
                await TryAsync(worker => worker.ExpireAsync(orderId, stoppingToken));
            }
        }
        while (await WaitAsync(timer, stoppingToken));
    }

    private async Task TryAsync(Func<IOrderWorker, Task> work)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await work(scope.ServiceProvider.GetRequiredService<IOrderWorker>());
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            // The database may be away for a moment. The orders are still there the next time.
            LogFailed(e);
        }
        catch (OperationCanceledException)
        {
            // The application stops.
        }
    }

    private static async Task<bool> WaitAsync(PeriodicTimer timer, CancellationToken stoppingToken)
    {
        try
        {
            return await timer.WaitForNextTickAsync(stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    [LoggerMessage(LogLevel.Error, "Expiring unpaid orders, old positions or old requests of tables failed and will be tried again")]
    private partial void LogFailed(Exception e);
}
