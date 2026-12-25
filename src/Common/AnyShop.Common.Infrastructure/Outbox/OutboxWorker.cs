using AnyShop.Common.Application.Outbox;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace AnyShop.Common.Infrastructure.Outbox;

/// <summary>Works through the outbox for as long as the application runs.</summary>
public sealed partial class OutboxWorker(IServiceScopeFactory scopes, OutboxOptions options, OutboxSignal signal, ILogger<OutboxWorker> logger) : BackgroundService
{
    private static readonly TimeSpan BetweenCleanings = TimeSpan.FromHours(1);

    /// <summary>Several lanes, because one slow answer from outside must not hold up everything else.</summary>
    protected override Task ExecuteAsync(CancellationToken stoppingToken) =>
        Task.WhenAll([
            .. Enumerable.Range(0, options.Lanes).Select(_ => RepeatAsync(processor => processor.ProcessNextAsync(stoppingToken), signal.WaitAsync, stoppingToken)),
            RepeatAsync(processor => processor.CleanAsync(stoppingToken), ct => Task.Delay(BetweenCleanings, ct), stoppingToken),
        ]);

    /// <param name="work">Tells whether there can be more.</param>
    private async Task RepeatAsync(Func<IOutboxProcessor, Task<bool>> work, Func<CancellationToken, Task> waitAsync, CancellationToken stoppingToken)
    {
        try
        {
            while (true)
            {
                try
                {
                    while (await InScopeAsync(work))
                    {
                    }
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    // The database may be away for a moment. The work is saved there, so nothing is lost.
                    LogFailed(e);
                }

                await waitAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException)
        {
            // The application stops.
        }
    }

    private async Task<bool> InScopeAsync(Func<IOutboxProcessor, Task<bool>> work)
    {
        await using var scope = scopes.CreateAsyncScope();
        return await work(scope.ServiceProvider.GetRequiredService<IOutboxProcessor>());
    }

    [LoggerMessage(LogLevel.Error, "The outbox could not be read and will be tried again")]
    private partial void LogFailed(Exception e);
}
