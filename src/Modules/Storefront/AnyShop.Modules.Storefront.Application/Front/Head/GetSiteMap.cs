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
[Public]
public sealed record GetSiteMapQuery : IQuery<SiteMap>;

/// <param name="Paths">Empty while the web shop is closed. Then search engines should not look at it at all.</param>
public sealed record SiteMap(IReadOnlyList<string> Paths);

internal sealed class GetSiteMapQueryHandler(IWebShop shop, IShownGoods goods, IConfigurationReader configuration) : IQueryHandler<GetSiteMapQuery, SiteMap>
{
    /// <summary>One file can have 50,000 addresses. Search engines find older products of a bigger shop through its pages.</summary>
    private const int MostProducts = 49_000;

    public async Task<Result<SiteMap>> HandleAsync(GetSiteMapQuery query, CancellationToken ct)
    {
        if (!await shop.IsVisibleAsync(ct))
        {
            return new SiteMap([]);
        }

        var pages = (await configuration.GetItemsAsync(PagesSection.SectionName, ct)).Keys.Where(k => k != PageDefinition.HomeKey).Order(StringComparer.Ordinal);
        return new SiteMap(
        [
            "/", "/products", .. pages.Select(k => $"/{Uri.EscapeDataString(k)}"),
            .. (await goods.GetCategorySlugsAsync(ct)).Select(s => $"/products?category={Uri.EscapeDataString(s)}"),
            .. (await goods.GetProductSlugsAsync(MostProducts, ct)).Select(s => $"/product/{Uri.EscapeDataString(s)}"),
        ]);
    }
}
