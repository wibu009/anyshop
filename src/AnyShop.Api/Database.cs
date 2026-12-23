using AnyShop.Modules.Catalog;
using AnyShop.Modules.Identity;
using AnyShop.Modules.Inventory;
using AnyShop.Modules.Orders;
using AnyShop.Modules.Payments;
using AnyShop.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace AnyShop.Api;

internal static class Database
{
    private static readonly ModuleAssemblies Modules = new(
    [
        typeof(IdentityModule).Assembly,
        typeof(CatalogModule).Assembly,
        typeof(InventoryModule).Assembly,
        typeof(PaymentsModule).Assembly,
        typeof(OrdersModule).Assembly,
    ]);

    public static void AddAnyShopDatabase(this IServiceCollection services, string connectionString)
    {
        services.AddSingleton(Modules);
        services.AddDbContext<AnyShopDbContext>(options => Configure(options, connectionString));
    }

    private static void Configure(DbContextOptionsBuilder options, string connectionString) =>
        options
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsAssembly(typeof(Database).Assembly.GetName().Name))
            .UseSnakeCaseNamingConvention();

    /// <summary>Lets "dotnet ef migrations add" build the model without starting the application.</summary>
    internal sealed class DesignTimeFactory : IDesignTimeDbContextFactory<AnyShopDbContext>
    {
        public AnyShopDbContext CreateDbContext(string[] args)
        {
            var options = new DbContextOptionsBuilder<AnyShopDbContext>();
            Configure(options, "Host=localhost;Database=design_time_only");
            return new AnyShopDbContext(options.Options, Modules);
        }
    }
}
