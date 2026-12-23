using AnyShop.Modules.Identity;
using AnyShop.Modules.Inventory;
using AnyShop.Modules.Orders;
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
        await OrdersModule.CheckCurrencyAsync(db, scope.ServiceProvider.GetRequiredService<Currency>(), CancellationToken.None);
        await scope.ServiceProvider.GetRequiredService<AccountSeeder>().RunAsync(CancellationToken.None);
        await InventoryModule.EnsureLocationAsync(db, "Main shop", CancellationToken.None);
        if (scope.ServiceProvider.GetRequiredService<IdentitySettings>().AiAgentAccounts)
        {
            await InventoryModule.EnsureLocationAsync(db, AiAgentAccounts.LocationName, CancellationToken.None);
        }
    }
}
