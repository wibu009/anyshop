using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Storefront.Application.Design;
using AnyShop.Modules.Storefront.Contracts;
using AnyShop.Modules.Storefront.Domain.Design;

namespace AnyShop.Modules.Storefront.Application.Front.Head;

/// <summary>The addresses of all pages that search engines should know.</summary>
/// <param name="WithPaths">False to ask only whether there is something to look at.</param>
[Public]
public sealed record GetSiteMapQuery(bool WithPaths = true) : IQuery<SiteMap>;

/// <param name="IsVisible">False while the web shop is closed. Then search engines should not look at it at all.</param>
public sealed record SiteMap(bool IsVisible, IReadOnlyList<string> Paths);

internal sealed class GetSiteMapQueryHandler(IWebShop shop, IShownGoods goods, IConfigurationReader configuration) : IQueryHandler<GetSiteMapQuery, SiteMap>
{
    /// <summary>One file can have 50,000 addresses. A bigger shop needs an index of several files, so the oldest products are missing until somebody builds that.</summary>
    private const int MostProducts = 49_000;

    public async Task<Result<SiteMap>> HandleAsync(GetSiteMapQuery query, CancellationToken ct)
    {
        var isVisible = await shop.IsVisibleAsync(ct);
        if (!isVisible || !query.WithPaths)
        {
            return new SiteMap(isVisible, []);
        }

        var pages = (await configuration.GetItemsAsync(PagesSection.SectionName, ct)).Keys.Where(k => k != PageDefinition.HomeKey).Order(StringComparer.Ordinal);
        return new SiteMap(isVisible,
        [
            "/", "/products", .. pages.Select(k => $"/{Uri.EscapeDataString(k)}"),
            .. (await goods.GetCategorySlugsAsync(ct)).Select(s => $"/products?category={Uri.EscapeDataString(s)}"),
            .. (await goods.GetProductSlugsAsync(MostProducts, ct)).Select(s => $"/product/{Uri.EscapeDataString(s)}"),
        ]);
    }
}
