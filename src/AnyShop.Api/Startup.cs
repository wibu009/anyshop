using AnyShop.Modules.Inventory;
using AnyShop.Shared;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Api;

internal static class Startup
{
    public static async Task PrepareDatabaseAsync(WebApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AnyShopDbContext>();
        await db.Database.MigrateAsync();
        await InventoryModule.EnsureLocationAsync(db, "Main shop", CancellationToken.None);
    }
}
