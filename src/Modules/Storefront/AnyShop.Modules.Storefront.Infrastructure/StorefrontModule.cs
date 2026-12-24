using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Modules.Storefront.Application;
using AnyShop.Modules.Storefront.Application.Front;
using AnyShop.Modules.Storefront.Application.Media;
using AnyShop.Modules.Storefront.Application.Designer;
using AnyShop.Modules.Storefront.Domain.Designer;
using AnyShop.Modules.Storefront.Domain.Media;
using AnyShop.Modules.Storefront.Domain.Wishes;
using AnyShop.Modules.Storefront.Infrastructure.Designer;
using AnyShop.Modules.Storefront.Infrastructure.Media;
using AnyShop.Modules.Storefront.Infrastructure.Wishes;
using AnyShop.Modules.Storefront.Presentation.Mcp;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.Modules.Storefront.Infrastructure;

public static class StorefrontModule
{
    /// <param name="localAi">Where an AI runs in the network of the server, if there is one.</param>
    /// <param name="webUrl">Where the web app runs, for links that show a draft.</param>
    public static IServiceCollection AddStorefrontModule(this IServiceCollection services, Uri webUrl, Uri? localAi)
    {
        services.AddMcpServer().WithTools<DesignTools>();
        services.AddHttpClient<IPictureDownload, PictureDownload>(http =>
            {
                http.Timeout = TimeSpan.FromSeconds(15);
                // Some picture sites refuse requests without a name.
                http.DefaultRequestHeaders.UserAgent.ParseAdd("AnyShop/1.0");
            })
            .ConfigurePrimaryHttpMessageHandler(PictureDownload.CreateHandler);
        // An answer with many edits takes a while. Nobody needs one of 20 MB.
        static void Limit(HttpClient client) => (client.Timeout, client.MaxResponseContentBufferSize) = (TimeSpan.FromMinutes(5), 20 * 1024 * 1024);
        services.AddHttpClient(DesignerAi.Known, Limit).ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false });
        services.AddHttpClient(DesignerAi.PublicOnly, Limit).ConfigurePrimaryHttpMessageHandler(() =>
        {
            // A provider that sends us somewhere else does not get the design there.
            var handler = PictureDownload.CreateHandler();
            handler.AllowAutoRedirect = false;
            return handler;
        });
        services.AddHttpClient(DesignerAi.Local, client => (client.Timeout, client.MaxResponseContentBufferSize) = (TimeSpan.FromMinutes(20), 20 * 1024 * 1024))
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false, UseProxy = false });
        return services
            .AddStorefrontApplication()
            .AddEndpoints(Presentation.AssemblyReference.Assembly)
            .AddSingleton(new WebAddress(webUrl))
            .AddSingleton(new LocalAi(localAi))
            .AddScoped<IMediaRepository, MediaRepository>()
            .AddScoped<IWishRepository, WishRepository>()
            .AddScoped<IDesignerRepository, DesignerRepository>()
            .AddSingleton<IDesignerAi, DesignerAi>()
            .AddHostedService<DesignerService>();
    }
}
