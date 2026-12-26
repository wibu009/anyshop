using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Unicode;
using System.Xml.Linq;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Modules.Storefront.Application.Front;
using AnyShop.Modules.Storefront.Application.Front.Head;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Storefront.Presentation;

/// <summary>For search engines, and for apps that show a picture of a link. The web server asks for it, see <c>ops/Caddyfile</c>.</summary>
internal sealed class HeadEndpoints : IEndpoint
{
    /// <summary>Everything that means something in HTML is escaped. Letters of all languages stay readable.</summary>
    private static readonly HtmlEncoder Html = HtmlEncoder.Create(UnicodeRanges.All);

    public void Map(IEndpointRouteBuilder api)
    {
        // Over the limit, the web server sends the page without these lines, so nobody stands before a closed door.
        var shop = api.MapGroup("/web-shop").AllowAnonymous();
        shop.MapGet("/head", async (string? address, WebAddress web, IQueryHandler<GetPageHeadQuery, PageHead> handler, CancellationToken ct) =>
            TypedResults.Content(Write((await handler.HandleAsync(new GetPageHeadQuery(address), ct)).Value, web), "text/html", Encoding.UTF8)).RequireRateLimiting(RateLimits.PageHead);

        shop.MapGet("/robots.txt", async (WebAddress web, IQueryHandler<GetSiteMapQuery, SiteMap> handler, CancellationToken ct) =>
            TypedResults.Text(!(await handler.HandleAsync(new GetSiteMapQuery(WithPaths: false), ct)).Value.IsVisible ? "User-agent: *\nDisallow: /\n"
                // A search engine runs the page like a browser, so it needs what the page asks for. A cart and the like say "noindex", and a page that nobody may read cannot say that.
                : $"User-agent: *\nAllow: /api/web-shop/\nDisallow: /api/\nDisallow: /admin/\nDisallow: /paid/\nDisallow: /table/\n\nSitemap: {new Uri(web.Root, "/sitemap.xml")}\n")).RequireRateLimiting(RateLimits.Read);

        shop.MapGet("/sitemap.xml", async (WebAddress web, IQueryHandler<GetSiteMapQuery, SiteMap> handler, CancellationToken ct) =>
        {
            XNamespace ns = "http://www.sitemaps.org/schemas/sitemap/0.9";
            var paths = (await handler.HandleAsync(new GetSiteMapQuery(), ct)).Value.Paths;
            var document = new XElement(ns + "urlset", paths.Select(p => new XElement(ns + "url", new XElement(ns + "loc", new Uri(web.Root, p).AbsoluteUri))));
            return TypedResults.Text($"<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n{document}", "application/xml", Encoding.UTF8);
        }).RequireRateLimiting(RateLimits.Read);
    }

    private static string Write(PageHead head, WebAddress web)
    {
        var lines = new List<string> { $"<title>{Html.Encode(head.Title)}</title>" };
        if (head.Path is not { } path)
        {
            // A cart, a search, or a page that is not there.
            lines.Add("<meta name=\"robots\" content=\"noindex\" data-head>");
            return string.Join('\n', lines);
        }

        var address = new Uri(web.Root, path).AbsoluteUri;
        var picture = head.ImageId is { } id ? new Uri(web.Root, $"/api/web-shop/media/{id}").AbsoluteUri : null;
        lines.Add($"<link rel=\"canonical\" href=\"{Html.Encode(address)}\" data-head>");
        if (head.Description is not null)
        {
            lines.Add($"<meta name=\"description\" content=\"{Html.Encode(head.Description)}\">");
        }

        foreach (var (key, value) in new[]
        {
            ("og:site_name", head.ShopName), ("og:type", head.Product is null ? "website" : "product"), ("og:title", head.Name), ("og:description", head.Description), ("og:url", address), ("og:image", picture),
        })
        {
            if (value is not null)
            {
                lines.Add($"<meta property=\"{key}\" content=\"{Html.Encode(value)}\" data-head>");
            }
        }

        lines.Add($"<meta name=\"twitter:card\" content=\"{(picture is null ? "summary" : "summary_large_image")}\" data-head>");
        if (head.Product is { } product)
        {
            // Numbers for machines, so without the way in which this shop writes prices.
            var offer = product.Price == product.HighestPrice
                ? new JsonObject { ["@type"] = "Offer", ["price"] = DecimalText.Format(product.Price) }
                : new JsonObject { ["@type"] = "AggregateOffer", ["lowPrice"] = DecimalText.Format(product.Price), ["highPrice"] = DecimalText.Format(product.HighestPrice) };
            offer["priceCurrency"] = product.Currency;
            offer["availability"] = product.IsAvailable ? "https://schema.org/InStock" : product.IsPreorder ? "https://schema.org/PreOrder" : "https://schema.org/OutOfStock";
            offer["url"] = address;
            var data = new JsonObject { ["@context"] = "https://schema.org", ["@type"] = "Product", ["name"] = head.Name, ["offers"] = offer };
            if (head.Description is not null)
            {
                data["description"] = head.Description;
            }

            if (product.Rating is { } rating)
            {
                data["aggregateRating"] = new JsonObject { ["@type"] = "AggregateRating", ["ratingValue"] = DecimalText.Format(rating.Average), ["reviewCount"] = rating.Count };
            }

            if (picture is not null)
            {
                data["image"] = picture;
            }

            // The usual encoder also escapes <, > and &, so nothing in a name can end the element.
            lines.Add($"<script type=\"application/ld+json\" data-head>{JsonSerializer.Serialize(data)}</script>");
        }

        return string.Join('\n', lines);
    }
}
