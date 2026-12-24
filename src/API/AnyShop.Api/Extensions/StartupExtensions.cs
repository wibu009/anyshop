using AnyShop.Common.Application;
using AnyShop.Common.Infrastructure.Data;
using AnyShop.Common.Infrastructure.Secrets;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

namespace AnyShop.Api.Extensions;

internal static partial class StartupExtensions
{
    /// <summary>Creates or updates the database and the first records, before the first request. Several servers do it one after another.</summary>
    public static async Task PrepareAsync(this WebApplication app, CancellationToken ct = default)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AnyShopDbContext>().Database;
        var creator = database.GetService<IRelationalDatabaseCreator>();
        if (!await creator.ExistsAsync(ct))
        {
            await creator.CreateAsync(ct);
        }

        // Its own connection, so nothing that the work below does can lose the lock. It ends with the connection.
        await using var side = app.Services.GetRequiredService<SideConnections>().Open();
        var gate = side.Database;
        await gate.OpenConnectionAsync(ct);
        gate.SetCommandTimeout(TimeSpan.FromMinutes(10));
        LogWaiting(app.Logger);
        await gate.ExecuteSqlAsync($"SELECT pg_advisory_lock(hashtextextended('startup', 0))", ct);
        LogPreparing(app.Logger);
        try
        {
            await database.MigrateAsync(ct);
            ServerKeys.Prepare(app.Services);
            foreach (var task in scope.ServiceProvider.GetServices<IStartupTask>())
            {
                await task.RunAsync(ct);
            }
        }
        finally
        {
            // The pool keeps the connection, so the lock has to go by itself.
            await gate.ExecuteSqlAsync($"SELECT pg_advisory_unlock(hashtextextended('startup', 0))", CancellationToken.None);
        }
    }

    [LoggerMessage(LogLevel.Information, "Waiting until no other server prepares the database")]
    private static partial void LogWaiting(ILogger logger);

    [LoggerMessage(LogLevel.Information, "Preparing the database")]
    private static partial void LogPreparing(ILogger logger);
}
