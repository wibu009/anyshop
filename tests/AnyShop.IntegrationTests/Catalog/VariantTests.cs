using System.Net;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Catalog.Application.Products;
using AnyShop.Modules.Orders.Application.CounterSales.ScanCode;

namespace AnyShop.IntegrationTests.Catalog;

public sealed class VariantTests(Shop shop) : IClassFixture<Shop>
{
    private static readonly object ShirtType = new
    {
        name = "Shirt", attributes = Array.Empty<object>(),
        options = new object[] { new { key = "size", name = "Size", values = new[] { "S", "M" } }, new { key = "color", name = "Color" } },
    };

    [Fact]
    public async Task Every_combination_of_options_becomes_a_variant()
    {
        var shirt = await AddShirtAsync("TEE", new { size = new[] { "S", "M", " s " }, color = new[] { "Đỏ tươi", "Blue" } });

        Assert.Equal(["TEE-S-DOTUOI", "TEE-S-BLUE", "TEE-M-DOTUOI", "TEE-M-BLUE"], shirt.Variants.Select(v => v.Sku));
        Assert.Equal(("S", "Đỏ tươi"), (shirt.Variants[0].Options["size"], shirt.Variants[0].Options["color"]));

        var more = await AddVariantsAsync(shirt.Id, new { size = new[] { "s", "L" }, color = new[] { "blue" } });
        Assert.Equal("TEE-L-BLUE", Assert.Single(more.Read<ProductResponse>().Variants, v => shirt.Variants.All(old => old.Id != v.Id)).Sku);
        Assert.Equal("no_new_variants", (await AddVariantsAsync(shirt.Id, new { size = new[] { "S" }, color = new[] { "BLUE" } })).ErrorCode);
    }

    [Fact]
    public async Task Sizes_stay_in_the_order_in_which_somebody_entered_them()
    {
        // All of them are created in the same moment.
        string[] sizes = [.. Enumerable.Range(0, 20).Select(i => $"{40 - i}")];
        var shirt = await AddShirtAsync("ORDER", new { size = sizes });
        Assert.Equal(sizes, shirt.Variants.Select(v => v.Options["size"]));
        await AddVariantsAsync(shirt.Id, new { size = new[] { "10" } });
        Assert.Equal([.. sizes, "10"], (await shop.GetAsync<List<ProductResponse>>("/api/products")).Single(p => p.Id == shirt.Id).Variants.Select(v => v.Options["size"]));
    }

    [Fact]
    public async Task Values_that_look_the_same_in_a_sku_still_get_different_skus()
    {
        var shirt = await AddShirtAsync("SAME", new { color = new[] { "Do", "Đỏ", "红", "蓝" } });
        Assert.Equal(["SAME-DO", "SAME-DO-2", "SAME", "SAME-2"], shirt.Variants.Select(v => v.Sku));
    }

    [Fact]
    public async Task Adding_the_same_variant_twice_at_once_adds_it_once()
    {
        var shirt = await AddShirtAsync("RACE", new { size = new[] { "S" } });
        var replies = await shop.Database.OverlapAsync($"SELECT 1 FROM products WHERE id = '{shirt.Id}' FOR UPDATE",
            () => AddVariantsAsync(shirt.Id, new { size = new[] { "M" } }), () => AddVariantsAsync(shirt.Id, new { size = new[] { "m" } }));
        Assert.Single(replies, r => r.Status == HttpStatusCode.OK);
        Assert.Single(replies, r => r.ErrorCode is "no_new_variants");
    }

    [Fact]
    public async Task Impossible_options_are_refused()
    {
        var many = Enumerable.Range(0, 15).Select(i => $"V{i}").ToArray();
        Assert.Contains("more than 200", (await CreateShirtAsync("X1", new { size = many, color = many })).Body);
        Assert.Contains("no such option", (await CreateShirtAsync("X2", new { smell = new[] { "Rose" } })).Body);
        Assert.Equal(HttpStatusCode.BadRequest, (await CreateShirtAsync("X3", new { size = new[] { new string('x', 51) } })).Status);
    }

    [Fact]
    public async Task Another_product_or_a_long_sku_never_blocks_a_new_variant()
    {
        var first = await AddShirtAsync("DUP", new { size = new[] { "S" } });
        await AddShirtAsync("DUP", new { size = new[] { "M" } });
        var more = (await AddVariantsAsync(first.Id, new { size = new[] { "M", "L" } })).Read<ProductResponse>();
        Assert.Equal(["DUP-S", "DUP-M-2", "DUP-L"], more.Variants.Select(v => v.Sku));

        var beginning = new string('X', 60);
        var longSku = await AddShirtAsync(beginning + "ABCD", new { size = new[] { "S" } });
        longSku = (await AddVariantsAsync(longSku.Id, new { size = new[] { "Extra large" } })).Read<ProductResponse>();
        Assert.Equal([beginning + "AB-S", beginning[..53] + "-EXTRALARGE"], longSku.Variants.Select(v => v.Sku));
    }

    [Fact]
    public async Task A_barcode_finds_one_active_variant()
    {
        var shirt = await AddShirtAsync("BAR", new { size = new[] { "S", "M" } });
        var (small, medium) = (shirt.Variants[0].Id, shirt.Variants[1].Id);
        Task<Reply> SetBarcodeAsync(Guid id, string? barcode) => shop.Owner.SendAsync(HttpMethod.Put, $"/api/variants/{id}/barcode", new { barcode });
        async Task<string?> ScanAsync(string code) =>
            (await shop.Owner.SendAsync(HttpMethod.Get, $"/api/counter-sales/scan?code={code}&locationId={shop.LocationId}")) is { Status: HttpStatusCode.OK } found
                ? found.Read<ScanResponse>().Sku : null;

        Assert.Equal(HttpStatusCode.OK, (await SetBarcodeAsync(small, " 8938505974194 ")).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await SetBarcodeAsync(medium, "8938505974194")).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await SetBarcodeAsync(medium, "89 38")).Status);
        Assert.Equal(("BAR-S", "BAR-M", null), (await ScanAsync("8938505974194"), await ScanAsync("bar-m"), await ScanAsync("nothing")));

        // An archived variant gives its barcode away, and then cannot come back with it.
        await shop.PostAsync($"/api/variants/{small}/archive", new { });
        Assert.Equal(HttpStatusCode.OK, (await SetBarcodeAsync(medium, "8938505974194")).Status);
        Assert.Equal("BAR-M", await ScanAsync("8938505974194"));
        Assert.Equal(HttpStatusCode.BadRequest, (await shop.PostAsync($"/api/variants/{small}/restore", new { })).Status);
        await SetBarcodeAsync(small, "");
        Assert.Equal(HttpStatusCode.OK, (await shop.PostAsync($"/api/variants/{small}/restore", new { })).Status);
    }

    [Fact]
    public async Task An_archived_variant_can_be_sold_out_but_not_bought_in()
    {
        var shirt = (await AddShirtAsync("OLD", new { size = new[] { "S" } })).Variants[0].Id;
        await shop.ReceiveAsync(shirt, 2, 50_000);
        await shop.PostAsync($"/api/variants/{shirt}/archive", new { });

        Assert.Equal("variant_archived", (await shop.ReceiveAsync(shirt, 1, 50_000)).ErrorCode);
        var order = await shop.SellOkAsync(shirt, total: 100_000);
        Assert.Equal("Size: S", order.Lines[0].Options);
        Assert.Equal(HttpStatusCode.Created, (await shop.ReturnPartAsync(order, 1)).Status);
    }

    [Fact]
    public async Task The_way_stock_is_counted_cannot_change_once_there_was_stock()
    {
        object Type(string mode) => new { name = "Gadget", trackingMode = mode, attributes = Array.Empty<object>() };
        var type = await shop.AddTypeAsync("gadget", Type("Quantity"));
        var product = (await shop.PostAsync("/api/products", new { productTypeId = type.Id, name = "G", sku = "G-1", price = 1 })).Read<ProductResponse>();
        await shop.AddTypeAsync("gadget", Type("Serial"));
        await shop.AddTypeAsync("gadget", Type("Quantity"));
        await shop.ReceiveAsync(product.Variants[0].Id, 1, 1);
        await shop.SellOkAsync(product.Variants[0].Id, total: 1);

        var draft = await shop.Owner.CreateDraftAsync(new Change("productTypes", "gadget", Type("Serial")));
        Assert.Contains("already had stock", Assert.Single(draft.Problems).Message);
    }

    /// <summary>The first receipt and the change of the type overlap: whichever is first, stock is never counted two ways.</summary>
    [Fact]
    public async Task A_first_receipt_and_a_change_of_tracking_at_once_never_both_win()
    {
        object Type(string mode) => new { name = "Widget", trackingMode = mode, attributes = Array.Empty<object>() };
        var type = await shop.AddTypeAsync("widget", Type("Quantity"));
        var variant = (await shop.PostAsync("/api/products", new { productTypeId = type.Id, name = "W", sku = "W-1", price = 1 })).Read<ProductResponse>().Variants[0].Id;
        var draft = await shop.Owner.CreateDraftAsync(new Change("productTypes", "widget", Type("Serial")));
        await shop.Owner.DraftActionAsync(draft, "approve");

        var replies = await shop.Database.OverlapAsync($"SELECT 1 FROM variants WHERE id = '{variant}' FOR UPDATE",
            () => shop.Owner.DraftActionAsync(draft, "publish"), () => shop.ReceiveAsync(variant, 1, 1));

        Assert.Single(replies, r => (int)r.Status < 300);
        Assert.All(replies, r => Assert.True((int)r.Status < 500, r.Body));
    }

    private Task<Reply> AddVariantsAsync(Guid productId, object options) =>
        shop.PostAsync($"/api/products/{productId}/variants", new { options, price = 100_000 });

    private async Task<Reply> CreateShirtAsync(string sku, object options)
    {
        var types = await shop.GetAsync<List<AnyShop.Modules.Catalog.Application.ProductTypes.ProductTypeResponse>>("/api/product-types");
        var type = types.SingleOrDefault(t => t.Key == "shirt") ?? await shop.AddTypeAsync("shirt", ShirtType);
        return await shop.PostAsync("/api/products", new { productTypeId = type.Id, name = $"Tee {sku}", sku, price = 100_000, options });
    }

    private async Task<ProductResponse> AddShirtAsync(string sku, object options)
    {
        var reply = await CreateShirtAsync(sku, options);
        Assert.True(reply.Status == HttpStatusCode.Created, reply.Body);
        return reply.Read<ProductResponse>();
    }
}
