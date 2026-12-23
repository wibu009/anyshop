using AnyShop.Common.Application.Access;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Storefront.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Storefront.Application;

internal sealed class WebShopState(IFeatures features, ISettings settings, ICurrentAccess access) : IWebShop
{
    public Task<bool> IsOpenAsync(CancellationToken ct) => features.IsEnabledAsync(WebShopFeature.Key, ct);

    public Task<decimal> GetMostPiecesAsync(CancellationToken ct) => settings.GetAsync(WebShopFeature.MaxPieces, ct);

    public async Task<bool> IsVisibleAsync(CancellationToken ct) => access.Find() is not null || await IsOpenAsync(ct);
}
