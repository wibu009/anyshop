using Microsoft.EntityFrameworkCore;

namespace AnyShop.Common.Infrastructure.Data;

/// <summary>
/// One context for all modules, so a use case can span modules in one transaction.
/// Modules do not reference each other's Domain project, which keeps them out of each other's tables.
/// </summary>
public sealed class AnyShopDbContext(DbContextOptions<AnyShopDbContext> options, ModuleAssemblies modules)
    : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        foreach (var assembly in modules.Assemblies)
        {
            modelBuilder.ApplyConfigurationsFromAssembly(assembly);
        }
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Room for any currency's smallest unit and for fractional quantities later.
        configurationBuilder.Properties<decimal>().HavePrecision(28, 4);
    }
}
