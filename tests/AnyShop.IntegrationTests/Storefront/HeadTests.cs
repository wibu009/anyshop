using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Catalog.Application.Products;

namespace AnyShop.IntegrationTests.Storefront;

/// <summary>What search engines read, and apps in which somebody shares a link. None of them runs a script.</summary>
public sealed class HeadTests : IAsyncLifetime
{
    private Shop _shop = null!;
    private HttpClient _visitor = null!;

    public async ValueTask InitializeAsync()
    {
        _shop = await Shop.StartAsync();
        _visitor = _shop.Factory.CreateBrowser();
        await _shop.Owner.PublishAsync(new Change("settings", "shop-name", new { value = "Tiệm sách <Mai>" }));
    }

    public ValueTask DisposeAsync() => _shop.DisposeAsync();

    [Fact]
    public async Task Every_page_says_what_it_is()
    {
        await _shop.OpenWebShopAsync();
        var book = await _shop.AddBookAsync(price: 90_000, stock: 1);
        var product = (await _shop.GetAsync<List<ProductResponse>>("/api/products")).Single(p => p.Variants.Any(v => v.Id == book));
        var named = await _shop.Owner.SendAsync(HttpMethod.Put, $"/api/products/{product.Id}", new
        {
            name = "Số đỏ </script><script>alert(1)</script>", description = "A **funny** book.\n\n- About \"progress\"\n- " + new string('x', 400), isOnline = true, imageIds = Array.Empty<Guid>(),
        });
        Assert.True(named.Status == HttpStatusCode.OK, named.Body);
        await _shop.Owner.PublishAsync(new Change("pages", "about", new { title = "About us", description = "Who we are", blocks = Array.Empty<object>() }));

        var head = await HeadAsync($"/product/{product.Slug}?utm_source=mail&fbclid=1");
        Assert.Contains("<title>Số đỏ &lt;/script&gt;&lt;script&gt;alert(1)&lt;/script&gt; – Tiệm sách &lt;Mai&gt;</title>", head);
        Assert.Contains($"<link rel=\"canonical\" href=\"http://localhost:5173/product/{product.Slug}\"", head);
        Assert.Contains("content=\"A funny book. About &quot;progress&quot;", head);
        var data = JsonDocument.Parse(Regex.Match(head, "<script type=\"application/ld\\+json\" data-head>(.*)</script>").Groups[1].Value).RootElement;
        Assert.Equal(("Số đỏ </script><script>alert(1)</script>", "90000", "VND", "https://schema.org/InStock"), (data.GetProperty("name").GetString(),
            data.GetProperty("offers").GetProperty("price").GetString(), data.GetProperty("offers").GetProperty("priceCurrency").GetString(), data.GetProperty("offers").GetProperty("availability").GetString()));
        // Only the one that belongs there.
        Assert.Single(Regex.Matches(head, "<script"));

        Assert.Contains("<title>About us – Tiệm sách", await HeadAsync("/about"));
        Assert.Contains("og:description\" content=\"Who we are\"", await HeadAsync("/about"));
        Assert.Contains("<title>Tiệm sách &lt;Mai&gt;</title>", await HeadAsync("/"));
        Assert.Contains("href=\"http://localhost:5173/products\"", await HeadAsync("/products"));
        foreach (var hidden in new[] { "/cart", "/checkout", "/order", "/table/abc", "/product/nothing", "/nothing", "/products?search=a", "/product/a/b", "//evil.example/", "nonsense", "/%00", "" })
        {
            Assert.Contains("noindex", await HeadAsync(hidden));
            Assert.DoesNotContain("evil", await HeadAsync(hidden));
        }
    }

    [Fact]
    public async Task Search_engines_find_all_pages_and_nothing_while_the_shop_is_closed()
    {
        var book = await _shop.AddBookAsync();
        Assert.Equal("User-agent: *\nDisallow: /\n", (await GetAsync("/api/web-shop/robots.txt")).Body);
        Assert.Empty(await SiteMapAsync());
        var slug = (await _shop.GetAsync<List<ProductResponse>>("/api/products")).Single(p => p.Variants.Any(v => v.Id == book)).Slug;
        Assert.Contains("noindex", await HeadAsync($"/product/{slug}"));

        await _shop.OpenWebShopAsync();
        Assert.Contains("Sitemap: http://localhost:5173/sitemap.xml", (await GetAsync("/api/web-shop/robots.txt")).Body);
        // Not even its address shows something that nobody sells there.
        await _shop.AddIngredientAsync("Milk (ml)");
        Assert.Equal(["http://localhost:5173/", "http://localhost:5173/products", $"http://localhost:5173/product/{slug}"], await SiteMapAsync());
    }

    private Task<Reply> GetAsync(string path) => _visitor.SendAsync(HttpMethod.Get, path);

    private async Task<string> HeadAsync(string address)
    {
        var reply = await GetAsync($"/api/web-shop/head?address={Uri.EscapeDataString(address)}");
        // Always an answer, because the web server puts it into the page.
        Assert.Equal(HttpStatusCode.OK, reply.Status);
        return reply.Body;
    }

    private async Task<List<string>> SiteMapAsync() => [.. XDocument.Parse((await GetAsync("/api/web-shop/sitemap.xml")).Body).Descendants().Where(e => e.Name.LocalName == "loc").Select(e => e.Value)];
}
