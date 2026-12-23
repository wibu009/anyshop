using System.Reflection;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.Common.Infrastructure;

public static class CommonInfrastructure
{
    /// <param name="mappings">Assemblies with the entity configurations of the modules.</param>
    public static IServiceCollection AddCommonInfrastructure(
        this IServiceCollection services, Action<DbContextOptionsBuilder> configureDatabase, params Assembly[] mappings)
    {
        services.AddSingleton(new ModuleAssemblies(mappings));
        services.AddDbContext<AnyShopDbContext>(configureDatabase);
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IReadDb, ReadDb>();
        services.AddSingleton(TimeProvider.System);
        return services;
    }
}
