using AnyShop.Common.Infrastructure;
using AnyShop.Common.Infrastructure.Data;
using AnyShop.Modules.Accounting.Infrastructure;
using AnyShop.Modules.Catalog.Infrastructure;
using AnyShop.Modules.Configuration.Infrastructure;
using AnyShop.Modules.Identity.Infrastructure;
using AnyShop.Modules.Inventory.Infrastructure;
using AnyShop.Modules.Orders.Infrastructure;
using AnyShop.Modules.Payments.Infrastructure;
using AnyShop.Modules.Storefront.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using System.Reflection;

namespace AnyShop.Api.Extensions;

internal static class DatabaseExtensions
{
    private static readonly Assembly[] Mappings =
    [
        typeof(IdentityModule).Assembly,
        typeof(ConfigurationModule).Assembly,
        typeof(CatalogModule).Assembly,
        typeof(InventoryModule).Assembly,
        typeof(PaymentsModule).Assembly,
        typeof(OrdersModule).Assembly,
        typeof(AccountingModule).Assembly,
        typeof(StorefrontModule).Assembly,
    ];

    public static IServiceCollection AddAnyShopDatabase(this IServiceCollection services, string connectionString, string? secretKey) =>
        services.AddCommonInfrastructure(options => Configure(options, connectionString), secretKey, Mappings);

    private static void Configure(DbContextOptionsBuilder options, string connectionString) =>
        options
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsAssembly(typeof(DatabaseExtensions).Assembly.GetName().Name))
            .UseSnakeCaseNamingConvention();

    /// <summary>Lets "dotnet ef migrations add" build the model without starting the application.</summary>
    internal sealed class DesignTimeFactory : IDesignTimeDbContextFactory<AnyShopDbContext>
    {
        public AnyShopDbContext CreateDbContext(string[] args)
        {
            var options = new DbContextOptionsBuilder<AnyShopDbContext>();
            Configure(options, "Host=localhost;Database=design_time_only");
            return new AnyShopDbContext(options.Options, new ModuleAssemblies([typeof(CommonInfrastructure).Assembly, .. Mappings]));
        }
    }
}
