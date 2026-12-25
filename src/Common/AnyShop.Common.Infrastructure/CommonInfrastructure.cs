using System.Reflection;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Outbox;
using AnyShop.Common.Application.Secrets;
using AnyShop.Common.Infrastructure.Data;
using AnyShop.Common.Infrastructure.Outbox;
using AnyShop.Common.Infrastructure.Secrets;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.Common.Infrastructure;

public static class CommonInfrastructure
{
    /// <param name="configureSide">The same database, with a few connections of their own.</param>
    /// <param name="secretKey">What opens the secrets in the database. Without it, none can be saved.</param>
    /// <param name="mappings">Assemblies with the entity configurations of the modules.</param>
    public static IServiceCollection AddCommonInfrastructure(
        this IServiceCollection services, Action<DbContextOptionsBuilder> configureDatabase, Action<DbContextOptionsBuilder> configureSide, string? secretKey, OutboxOptions outbox, params Assembly[] mappings)
    {
        services.AddSingleton(new ModuleAssemblies([typeof(CommonInfrastructure).Assembly, .. mappings]));
        services.AddDbContext<AnyShopDbContext>(configureDatabase);
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IReadDb, ReadDb>();
        services.AddSingleton(TimeProvider.System);
        var secrets = new SecretBox(secretKey);
        services.AddSingleton<ISecretBox>(secrets);
        services.AddServerKeys(secrets);
        services.AddSingleton(provider => new SideConnections(configureSide, provider.GetRequiredService<ModuleAssemblies>()));
        services.AddSingleton<ITemporaryNotes, TemporaryNotes>();
        services.AddSingleton(outbox);
        services.AddSingleton<OutboxSignal>();
        services.AddScoped<OutboxNews>();
        services.AddScoped<IOutbox, Outbox.Outbox>();
        services.AddScoped<IOutboxProcessor, OutboxProcessor>();
        services.AddHostedService<OutboxWorker>();
        return services;
    }
}
