using AnyShop.Common.Application;
using AnyShop.Common.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Api.Extensions;

internal static class StartupExtensions
{
    /// <summary>Brings the database up to date and runs what the modules need first. Safe to repeat on every start.</summary>
    public static async Task PrepareAsync(this WebApplication app, CancellationToken ct = default)
    {
        await using var scope = app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AnyShopDbContext>().Database.MigrateAsync(ct);
        foreach (var task in scope.ServiceProvider.GetServices<IStartupTask>())
        {
            await task.RunAsync(ct);
        }
    }
}
