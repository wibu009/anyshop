using System.Net;
using System.Text.Json.Nodes;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Catalog.Application.Products;
using AnyShop.Modules.Catalog.Application.Shop.GetKinds;
using AnyShop.Modules.Catalog.Application.Shop.GetShopProduct;
using AnyShop.Modules.Catalog.Application.Shop.GetShopProducts;
using static AnyShop.IntegrationTests.Abstractions.WebShopClient;

namespace AnyShop.IntegrationTests.Storefront;

/// <summary>What visitors see of the products.</summary>
public sealed class ShopWindowTests : IAsyncLifetime
{
    private Shop _shop = null!;
    private Guid _shirtType;

    public async ValueTask InitializeAsync()
    {
        _shop = await Shop.StartAsync();
        await _shop.OpenWebShopAsync(withBankAccount: false);
        _shirtType = (await _shop.AddTypeAsync("shirt", new
        {
            name = "Áo thun",
            attributes = new object[]
            {
                new { key = "material", name = "Material", kind = "Choice", choices = new[] { "Cotton", "Linen" } }, new { key = "maker", name = "Maker", kind = "Text" },
            },
            options = new[] { new { key = "size", name = "Size", values = new[] { "S", "M", "L" } } },
        })).Id;
    }

    public ValueTask DisposeAsync() => _shop.DisposeAsync();

    [Fact]
    public async Task Customers_find_products_without_accents_by_every_word_and_with_filters()
    {
        var red = await AddShirtAsync("Áo đỏ Đà Nẵng", "Cotton", ["L", "S"], 100_000);
        await AddShirtAsync("Áo xanh", "Linen", ["M"], 200_000);
        await _shop.ReceiveAsync(red.Variants[0].Id, 3, 1);

        Assert.Equal(["ao-do-da-nang"], await FindAsync("search=da+nang+AO"));
        Assert.Equal(["ao-do-da-nang"], await FindAsync("search=cotton"));
        Assert.Empty(await FindAsync("search=da+nang+linen"));
        Assert.Equal(["ao-xanh", "ao-do-da-nang"], await FindAsync("kind=shirt"));
        Assert.Equal(["ao-do-da-nang", "ao-xanh"], await FindAsync("kind=shirt&sort=Cheapest"));
        Assert.Equal(["ao-do-da-nang"], await FindAsync("filter=o:size=S"));
        Assert.Equal(["ao-xanh", "ao-do-da-nang"], await FindAsync("filter=o:size=S&filter=o:size=M"));
        Assert.Empty(await FindAsync("filter=o:size=S&filter=a:material=Linen"));
        Assert.Equal(["ao-do-da-nang"], await FindAsync("inStock=true"));
        Assert.Equal(["ao-xanh"], await FindAsync("size=1"));
        Assert.Equal(["ao-do-da-nang"], await FindAsync("size=1&page=2"));
        foreach (var nonsense in new[] { "search=%25_%27%22", "filter=x", "filter=", "page=-5", "page=99999999", "size=100000", "kind=%00", "search=%00", "filter=%00=x", "filter=a:b=%00" })
        {
            Assert.True((await GetAsync($"products?{nonsense}")).Status is HttpStatusCode.OK or HttpStatusCode.BadRequest, nonsense);
        }

        var kind = Assert.Single((await GetAsync("kinds")).Read<List<KindResponse>>());
        Assert.Equal(("shirt", 2), (kind.Key, kind.Products));
        Assert.Equal(["S", "M", "L"], kind.Filters.Single(f => f.Key == "o:size").Values);
    }

    [Fact]
    public async Task A_product_shows_what_can_be_chosen_and_keeps_the_secrets_of_the_shop()
    {
        var shirt = await AddShirtAsync("Shirt", "Cotton", ["M", "S"], 100_000);
        var (medium, small) = (shirt.Variants[0].Id, shirt.Variants[1].Id);
        await _shop.ReceiveAsync(medium, 50, 54_321);
        var reply = await GetAsync("products/shirt");
        var product = reply.Read<ShopProductResponse>();
        Assert.Equal(["S", "M"], product.Options.Single().Values);
        Assert.Equal([10, 0], product.Variants.OrderByDescending(v => v.Available).Select(v => v.Available));
        Assert.Contains(product.Facts, f => f is { Name: "Material", Value: "Cotton" });
        Assert.True(!reply.Body.Contains("54321") && !reply.Body.Contains("\"50\"") && !reply.Body.Contains(shirt.Variants[0].Sku), reply.Body);

        await _shop.PostAsync($"/api/variants/{small}/archive", new { });
        Assert.Single((await GetAsync("products/shirt")).Read<ShopProductResponse>().Variants);
        Assert.Equal(HttpStatusCode.NotFound, (await GetAsync("products/unknown")).Status);
    }

    [Fact]
    public async Task Renaming_keeps_the_address_and_hiding_removes_the_product_from_the_window_but_not_from_the_counter()
    {
        var (first, second) = (await AddShirtAsync("Same name", "Cotton", ["M"], 1), await AddShirtAsync("Same name", "Cotton", ["M"], 1));
        Assert.Equal(("same-name", "same-name-2"), (first.Slug, second.Slug));
        var picture = await AddPictureAsync();
        async Task<Reply> ChangeAsync(object body) => await _shop.Owner.SendAsync(HttpMethod.Put, $"/api/products/{first.Id}", body);
        var changed = (await ChangeAsync(new { name = "New name", description = "Soft.\n\nVery.", isOnline = true, imageIds = new[] { picture } })).Read<ProductResponse>();
        Assert.Equal(("same-name", "New name"), (changed.Slug, changed.Name));
        Assert.Equal(["same-name"], await FindAsync("search=new"));
        Assert.Equal([picture], (await GetAsync("products/same-name")).Read<ShopProductResponse>().ImageIds);

        Assert.Contains("imageIds", (await ChangeAsync(new { name = "X", isOnline = true, imageIds = new[] { Guid.NewGuid() } })).Body);
        Assert.Contains("\"name\"", (await ChangeAsync(new { name = "", isOnline = true })).Body);

        await _shop.ReceiveAsync(first.Variants[0].Id, 1, 1);
        await ChangeAsync(new { name = "New name", isOnline = false });
        Assert.Equal(HttpStatusCode.NotFound, (await GetAsync("products/same-name")).Status);
        Assert.Equal(HttpStatusCode.Created, (await _shop.SellAsync(Guid.NewGuid(), 1, (first.Variants[0].Id, 1))).Status);
    }

    [Fact]
    public async Task While_the_web_shop_is_off_only_people_with_an_account_see_it()
    {
        await AddShirtAsync("Secret", "Cotton", ["M"], 1);
        await _shop.Owner.PublishAsync(new Change("features", "web-shop", new { enabled = false }));
        var staff = await _shop.AddStaffAsync([]);
        foreach (var path in new[] { "", "products", "products/secret", "kinds" })
        {
            Assert.Equal((HttpStatusCode.NotFound, HttpStatusCode.OK),
                ((await GetAsync(path)).Status, (await staff.Client.SendAsync(HttpMethod.Get, $"/api/web-shop/{path}")).Status));
        }

        Assert.False(JsonNode.Parse((await staff.Client.SendAsync(HttpMethod.Get, "/api/web-shop")).Body)!["isOpen"]!.GetValue<bool>());
        Assert.Equal(HttpStatusCode.NotFound, (await staff.Client.SendAsync(HttpMethod.Post, "/api/web-shop/orders", NewOrder(1, [(Guid.NewGuid(), 1)]).Body)).Status);
    }

    private Task<Reply> GetAsync(string path) => _shop.Factory.CreateBrowser().SendAsync(HttpMethod.Get, $"/api/web-shop/{path}");

    private async Task<IEnumerable<string>> FindAsync(string query)
    {
        var reply = await GetAsync($"products?{query}");
        Assert.True(reply.Status == HttpStatusCode.OK, reply.Body);
        return reply.Read<ShopProductsResponse>().Products.Select(p => p.Slug);
    }

    private async Task<ProductResponse> AddShirtAsync(string name, string material, string[] sizes, decimal price)
    {
        var reply = await _shop.PostAsync("/api/products", new
        {
            productTypeId = _shirtType, name, sku = $"S-{Guid.NewGuid():N}"[..20], price, attributes = new { material }, options = new { size = sizes },
        });
        Assert.True(reply.Status == HttpStatusCode.Created, reply.Body);
        return reply.Read<ProductResponse>();
    }

    private async Task<Guid> AddPictureAsync() => (await _shop.UploadAsync(DesignTests.Png())).Read<Modules.Storefront.Application.Media.MediaResponse>().Id;
}
