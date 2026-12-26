using System.Text.Json.Nodes;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Storefront.Application.Design;
using AnyShop.Modules.Storefront.Contracts;
using AnyShop.Modules.Storefront.Domain.Design;

namespace AnyShop.Modules.Storefront.Application.Front.Head;

/// <summary>
/// What search engines and apps show about a page of the web shop. They read the document as it comes from the server, and most
/// apps in which people share links run no scripts, so the web server puts this into it.
/// </summary>
/// <param name="Address">The path of the page and what follows it, such as <c>/products?category=tea</c>.</param>
[Public]
public sealed record GetPageHeadQuery(string? Address) : IQuery<PageHead>;

/// <param name="Title">What is in the tab, with the name of the shop.</param>
/// <param name="Name">Only what the page is about.</param>
/// <param name="Path">The one address of this page. Empty for a page that no search engine should show, such as a cart.</param>
public sealed record PageHead(string ShopName, string Title, string Name, string? Description, string? Path, Guid? ImageId, ProductHead? Product);

/// <summary>What search engines show next to a product.</summary>
public sealed record ProductHead(decimal Price, decimal HighestPrice, string Currency, bool IsAvailable, bool IsPreorder, ProductRating? Rating);

internal sealed class GetPageHeadQueryHandler(IWebShop shop, IShownGoods goods, IConfigurationReader configuration, FrontReader reader, ISettings settings, Currency currency)
    : IQueryHandler<GetPageHeadQuery, PageHead>
{
    private const int MostLetters = 200;
    private const int LongestAddress = 8000;

    /// <summary>What the list of products understands. Everything else in an address is for somebody's statistics and says nothing about the page.</summary>
    private static readonly string[] Choices = ["category", "search", "kind", "filter", "inStock", "onSale", "sort", "page"];

    public async Task<Result<PageHead>> HandleAsync(GetPageHeadQuery query, CancellationToken ct)
    {
        var name = await settings.GetAsync(ShopFormat.Name, ct) is { Length: > 0 } own ? own : "AnyShop";
        // Whoever reads this has no account, and a page that is not there has the same head as a closed shop.
        var nothing = new PageHead(name, name, name, Description: null, Path: null, ImageId: null, Product: null);
        if (!await shop.IsVisibleAsync(ct) || Split(query.Address) is not var (parts, choices))
        {
            return nothing;
        }

        return parts switch
        {
            [] => await ReadPageAsync(PageDefinition.HomeKey, nothing, ct) ?? nothing with { Path = "/" },
            ["products"] => await ReadProductsAsync(choices, nothing, ct),
            ["product", var slug] => await goods.FindProductAsync(slug, ct) is { } product
                ? nothing with
                {
                    Title = $"{product.Name} – {name}", Name = product.Name, Description = Shorten(product.Description), Path = $"/product/{Uri.EscapeDataString(product.Slug)}",
                    ImageId = product.ImageId ?? await FindLogoAsync(ct), Product = new ProductHead(product.Price, product.HighestPrice, currency.Code, product.IsAvailable, product.IsPreorder, product.Rating),
                }
                : nothing,
            [var key] when !PageDefinition.ReservedKeys.Contains(key) => await ReadPageAsync(key, nothing, ct) ?? nothing,
            _ => nothing,
        };
    }

    private async Task<PageHead?> ReadPageAsync(string key, PageHead nothing, CancellationToken ct)
    {
        // The start page of an event has the same address, so it also has its picture and words for as long as it lasts.
        var eventHome = key == PageDefinition.HomeKey ? reader.FindEvent(await configuration.GetItemsAsync(EventsSection.SectionName, ct))?[EventDefinition.HomeField] as JsonObject : null;
        if ((eventHome ?? (await configuration.GetItemsAsync(PagesSection.SectionName, ct)).GetValueOrDefault(key)) is not { } found)
        {
            return null;
        }

        var page = PageDefinition.Complete(found);
        var isHome = key == PageDefinition.HomeKey;
        var title = page["title"]!.ToString();
        return nothing with
        {
            Title = isHome ? nothing.ShopName : $"{title} – {nothing.ShopName}", Name = isHome ? nothing.ShopName : title, Description = Shorten(page["description"]!.ToString()),
            Path = isHome ? "/" : $"/{Uri.EscapeDataString(key)}", ImageId = PageDefinition.Images(page).Select(id => (Guid?)id).FirstOrDefault() ?? await FindLogoAsync(ct),
        };
    }

    /// <summary>A search or a filter is no page of its own, or a search engine would find the same goods in a thousand places.</summary>
    private async Task<PageHead> ReadProductsAsync(IReadOnlyDictionary<string, string> choices, PageHead nothing, CancellationToken ct)
    {
        if (choices.Keys.Any(k => k is not "category"))
        {
            return nothing;
        }

        var logo = await FindLogoAsync(ct);
        return !choices.TryGetValue("category", out var slug) ? nothing with { Path = "/products", ImageId = logo }
            : await goods.FindCategoryAsync(slug, ct) is { } category
                ? nothing with { Title = $"{category} – {nothing.ShopName}", Name = category, Path = $"/products?category={Uri.EscapeDataString(slug)}", ImageId = logo }
                : nothing;
    }

    private async Task<Guid?> FindLogoAsync(CancellationToken ct) =>
        ThemeSection.Complete((await configuration.GetItemsAsync(ThemeSection.SectionName, ct)).GetValueOrDefault(ThemeSection.SectionName))?["logo"] is { } logo
            && Guid.TryParse(logo.ToString(), out var id) ? id : null;

    /// <summary>Descriptions have signs for lists and bold text, which mean nothing here.</summary>
    private static string? Shorten(string text)
    {
        var plain = string.Join(' ', text.Replace("**", "", StringComparison.Ordinal).Split('\n').Select(l => l.Trim()).Select(l => l.StartsWith("- ", StringComparison.Ordinal) ? l[2..] : l).Where(l => l.Length > 0));
        if (plain.Length <= MostLetters)
        {
            return plain.Length == 0 ? null : plain;
        }

        var end = plain.LastIndexOf(' ', MostLetters);
        return $"{plain[..(end > MostLetters / 2 ? end : MostLetters)]}…";
    }

    /// <returns>Null for something that is no address.</returns>
    private static (string[] Parts, IReadOnlyDictionary<string, string> Choices)? Split(string? address)
    {
        if (address is not ['/', ..] || address.Length > LongestAddress)
        {
            return null;
        }

        var (path, rest) = address.Split('?', 2) is [var before, var after] ? (before, after) : (address, "");
        var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries).Select(Uri.UnescapeDataString).ToArray();
        var choices = new Dictionary<string, string>();
        foreach (var pair in rest.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var (key, value) = pair.Split('=', 2) is [var k, var v] ? (k, v) : (pair, "");
            if (Choices.Contains(key) && value.Length > 0)
            {
                choices[key] = Uri.UnescapeDataString(value.Replace('+', ' '));
            }
        }

        return parts.Concat(choices.Values).Any(p => p.Contains('\0')) ? null : (parts, choices);
    }
}
