using AnyShop.Common.Application;
using AnyShop.Modules.Configuration.Application.Drafts;
using AnyShop.Modules.Configuration.Application.Features;
using AnyShop.Modules.Configuration.Application.Presets;
using AnyShop.Modules.Configuration.Application.Settings;
using AnyShop.Modules.Configuration.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.Modules.Configuration.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddConfigurationApplication(this IServiceCollection services)
    {
        foreach (var setting in ShopFormat.All)
        {
            services.AddSingleton(setting);
        }

        return services
            .AddHandlers(typeof(DependencyInjection).Assembly)
            .AddScoped<ConfigurationEngine>()
            .AddScoped<IConfigurationSection, FeaturesSection>()
            .AddScoped<IConfigurationSection, SettingsSection>()
            .AddScoped<PublishedConfiguration>()
            .AddScoped<IConfigurationReader, ConfigurationReader>()
            .AddScoped<IDraftEditor, DraftEditor>()
            .AddScoped<IFeatures, FeatureReader>()
            .AddScoped<ISettings, SettingReader>()
            .AddSingleton<PresetLibrary>()
            .AddSingleton(AiAssistantFeature.Definition)
            .AddScoped<IStartupTask, InitialVersion>();
    }
}
