using System.Reflection;
using AnyShop.Common.Application;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Storefront.Application.Design;
using AnyShop.Modules.Storefront.Application.Designer;
using AnyShop.Modules.Storefront.Application.Front;
using AnyShop.Modules.Storefront.Application.Media;
using AnyShop.Modules.Storefront.Application.Wishes;
using AnyShop.Modules.Storefront.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.Modules.Storefront.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddStorefrontApplication(this IServiceCollection services) =>
        services
            .AddHandlers(typeof(DependencyInjection).Assembly)
            .AddSingleton(WebShopFeature.Definition)
            .AddSingleton<SettingDefinition>(WebShopFeature.MaxPieces)
            .AddSingleton<SettingDefinition>(WebShopFeature.PictureSpace)
            .AddScoped<IConfigurationSection, ThemeSection>()
            .AddScoped<IConfigurationSection, PagesSection>()
            .AddScoped<IConfigurationSection, EventsSection>()
            .AddScoped<IMediaLibrary, MediaLibrary>()
            .AddScoped<IWebShop, WebShopState>()
            .AddScoped<IShopEvents, ShopEvents>()
            .AddScoped<FrontReader>()
            .AddScoped<DraftFront>()
            .AddScoped<SharedDrafts>()
            .AddScoped<DesignCheck>()
            .AddScoped<DesignerAccounts>()
            .AddScoped<DesignerBreaks>()
            .AddScoped<IDesignerWork, DesignerWork>()
            .AddScoped<MediaSaver>()
            .AddScoped<WebPictures>();
}
