using System.Reflection;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Shared;

/// <summary>Assemblies whose entity configurations make up the database model.</summary>
public sealed record ModuleAssemblies(IReadOnlyList<Assembly> Assemblies);

/// <summary>
/// One context for all modules, so a use case can span modules in one transaction.
/// Entity classes are internal to their module, which keeps other modules out of their tables.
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

    /// <summary>
    /// Runs the work in one transaction. <paramref name="requestKey"/> makes requests with the same key
    /// wait for each other, so a repeated request always sees the finished result of the first one.
    /// </summary>
    public async Task<T> InTransactionAsync<T>(string requestKey, Func<Task<T>> work, CancellationToken ct)
    {
        await using var transaction = await Database.BeginTransactionAsync(ct);
        await Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({requestKey}, 0))", ct);
        var result = await work();
        await SaveChangesAsync(ct);
        // Past this point a client that hangs up must not leave the outcome half decided.
        await transaction.CommitAsync(CancellationToken.None);
        return result;
    }

    public void RequireTransaction()
    {
        if (Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("This operation must run inside a transaction.");
        }
    }
}
