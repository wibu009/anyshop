using System.Reflection;
using AnyShop.Common.Application;
using AnyShop.Modules.Configuration.Application.Features;
using AnyShop.Modules.Configuration.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.Modules.Configuration.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddConfigurationApplication(this IServiceCollection services) =>
        services
            .AddHandlers(typeof(DependencyInjection).Assembly)
            .AddScoped<ConfigurationEngine>()
            .AddScoped<IConfigurationSection, FeaturesSection>()
            .AddScoped<IFeatures, FeatureReader>()
            .AddSingleton(AiAssistantFeature.Definition)
            .AddScoped<IStartupTask, InitialVersion>();
}
