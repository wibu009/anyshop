using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Catalog.Application.Categories;
using AnyShop.Modules.Catalog.Application.Products;
using AnyShop.Modules.Storefront.Application.Media;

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
        Assert.DoesNotContain("Disallow: /order", (await GetAsync("/api/web-shop/robots.txt")).Body);
        // Only the one that belongs there.
        Assert.Single(Regex.Matches(head, "<script"));

        Assert.Contains("<title>About us – Tiệm sách", await HeadAsync("/about"));
        Assert.Contains("og:description\" content=\"Who we are\"", await HeadAsync("/about"));
        Assert.Contains("<title>Tiệm sách &lt;Mai&gt;</title>", await HeadAsync("/"));
        Assert.Contains("href=\"http://localhost:5173/products\"", await HeadAsync("/products"));
        foreach (var hidden in new[] { "/cart", "/checkout", "/order", "/table/abc", "/product/nothing", "/nothing", "/products?search=a", "/product/a/b", "//evil.example/", "nonsense", "/%00", "/products?kind=book", "" })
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

    [Fact]
    public async Task A_shared_link_has_the_picture_and_the_price_that_customers_pay()
    {
        await _shop.OpenWebShopAsync();
        var (first, logo) = ((await _shop.UploadAsync(DesignTests.Png(40, 30))).Read<MediaResponse>().Id, (await _shop.UploadAsync(DesignTests.Png(41, 30))).Read<MediaResponse>().Id);
        var book = await _shop.AddBookAsync(price: 90_000, stock: 0);
        var product = await ShowAsync(book, imageIds: [first]);
        var head = await HeadAsync($"/product/{product.Slug}?gbraid=1&srsltid={new string('x', 900)}");
        Assert.Contains($"og:image\" content=\"http://localhost:5173/api/web-shop/media/{first}\"", head);
        Assert.Contains("OutOfStock", head);

        // A page can choose its own picture.
        await _shop.Owner.PublishAsync(new Change("pages", "about", new { title = "About us", picture = logo.ToString(), blocks = Array.Empty<object>() }));
        Assert.Contains($"media/{logo}\"", await HeadAsync("/about"));
        await ShowAsync(book, isOnline: false);
        Assert.Contains("noindex", await HeadAsync($"/product/{product.Slug}"));
        Assert.DoesNotContain(await SiteMapAsync(), p => p.Contains("/product/"));
    }

    [Fact]
    public async Task Nobody_hears_about_a_category_without_goods()
    {
        await _shop.OpenWebShopAsync();
        var (shelf, inner) = (Guid.NewGuid(), Guid.NewGuid());
        await _shop.Owner.SendAsync(HttpMethod.Put, $"/api/categories/{shelf}", new { name = "Secret launch", position = 0 });
        await _shop.Owner.SendAsync(HttpMethod.Put, $"/api/categories/{inner}", new { name = "Inner", parentId = shelf, position = 0 });
        var book = await _shop.AddBookAsync();
        await ShowAsync(book, isOnline: false, categoryId: inner);
        var slug = (await _shop.GetAsync<List<CategoryResponse>>("/api/categories")).Single(c => c.Id == shelf).Slug;
        Assert.DoesNotContain("Secret", await HeadAsync($"/products?category={slug}"));
        Assert.DoesNotContain(await SiteMapAsync(), p => p.Contains("category"));

        await ShowAsync(book, categoryId: inner);
        var head = await HeadAsync($"/products?category={slug}&fbclid=1");
        Assert.Contains("<title>Secret launch – ", head);
        Assert.DoesNotContain("noindex", head);
        Assert.Contains("noindex", await HeadAsync($"/products?category={slug}&sort=Cheapest"));
        Assert.Equal(2, (await SiteMapAsync()).Count(p => p.Contains("category")));
    }

    /// <summary>Whoever opens many pages loses their own lines, and nobody else's. From outside, nobody can claim to be another visitor.</summary>
    [Fact]
    public async Task Every_visitor_has_a_limit_of_their_own()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var factory = new ShopFactory(database.ConnectionString) { Settings = new() { ["RateLimits:PageHead"] = "2", ["Shop:TrustedProxies:0"] = "127.0.0.1" } };
        factory.UseKestrel(0);
        factory.StartServer();
        using var web = new HttpClient { BaseAddress = factory.ClientOptions.BaseAddress };
        async Task<HttpStatusCode> AskAsync(string visitor, string? from = null)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "/api/web-shop/head?address=/");
            request.Headers.Add("X-Page-Visitor", visitor);
            if (from is not null)
            {
                request.Headers.Add("X-Forwarded-For", from);
            }

            return (await web.SendAsync(request)).StatusCode;
        }

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.TooManyRequests, HttpStatusCode.OK],
            [await AskAsync("198.51.100.1"), await AskAsync("198.51.100.1"), await AskAsync("198.51.100.1"), await AskAsync("198.51.100.2")]);
        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.TooManyRequests],
            [await AskAsync("198.51.100.3", "203.0.113.9"), await AskAsync("198.51.100.4", "203.0.113.9"), await AskAsync("198.51.100.5", "203.0.113.9")]);
    }

    private async Task<ProductResponse> ShowAsync(Guid variantId, bool isOnline = true, Guid? categoryId = null, Guid[]? imageIds = null)
    {
        var product = (await _shop.GetAsync<List<ProductResponse>>("/api/products")).Single(p => p.Variants.Any(v => v.Id == variantId));
        var saved = await _shop.Owner.SendAsync(HttpMethod.Put, $"/api/products/{product.Id}", new { name = product.Name, isOnline, categoryId, imageIds = imageIds ?? [] });
        Assert.True(saved.Status == HttpStatusCode.OK, saved.Body);
        return saved.Read<ProductResponse>();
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
