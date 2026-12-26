using System.Net;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Catalog.Application.ProductTypes;
using AnyShop.Modules.Catalog.Application.Products;
using AnyShop.Modules.Configuration.Application.Drafts.GetDraft;
using AnyShop.Modules.Configuration.Application.Presets;
using AnyShop.Modules.Configuration.Application.Presets.GetPresets;
using AnyShop.Modules.Configuration.Application.Settings.GetSettings;
using AnyShop.Modules.Configuration.Application.Shop.GetShop;
using AnyShop.Modules.Orders.Application.Orders.GetOrder;

namespace AnyShop.IntegrationTests.Configuration;

public sealed class PresetTests
{
    /// <summary>The acceptance check of milestone 3: three kinds of shops run on the same code.</summary>
    [Theory]
    [InlineData("book-shop", 7)]
    [InlineData("clothing-shop", 30)]
    [InlineData("phone-shop", 14)]
    [InlineData("cafe", 1)]
    public async Task A_shop_made_from_a_preset_can_receive_sell_and_return_everything_it_offers(string preset, int returnDays)
    {
        await using var shop = await Shop.StartAsync();
        var draft = (await shop.PostAsync($"/api/configuration/presets/{preset}/draft", new { })).Read<DraftResponse>();
        Assert.Empty(draft.Problems);
        foreach (var action in new[] { "approve", "publish" })
        {
            Assert.Equal(HttpStatusCode.OK, (await shop.Owner.DraftActionAsync(draft, action)).Status);
        }

        var types = (await shop.GetAsync<List<ProductTypeResponse>>("/api/product-types"))
            .Where(t => draft.Preview.Any(d => d.Section == "productTypes" && d.Key == t.Key)).ToList();
        Assert.NotEmpty(types);
        foreach (var type in types)
        {
            var reply = await shop.PostAsync("/api/products", new
            {
                productTypeId = type.Id, name = $"A {type.Name}", sku = type.Key, price = 100_000,
                attributes = type.Attributes.Where(a => a is { Required: true, IsArchived: false }).ToDictionary(a => a.Key, _ => "Something"),
                options = type.Options.ToDictionary(o => o.Key, o => o.Values.Take(2)),
            });
            Assert.True(reply.Status == HttpStatusCode.Created, reply.Body);
            var product = reply.Read<ProductResponse>();
            Assert.Equal(Math.Pow(2, type.Options.Count), product.Variants.Count);
            var (variant, serials, hasStock) = (product.Variants[0].Id, type.TrackingMode == "Serial", type.TrackingMode != "None");

            if (hasStock)
            {
                Assert.Equal(HttpStatusCode.Created, (serials
                    ? await shop.ReceiveSerialsAsync(variant, 60_000, "IMEI-1") : await shop.ReceiveAsync(variant, 1, 60_000)).Status);
            }

            if (type.IsIngredient)
            {
                Assert.Equal("is_ingredient", (await shop.SellAsync(Guid.NewGuid(), 100_000, (variant, 1))).ErrorCode);
                continue;
            }

            var sold = serials ? await shop.SellSerialAsync(variant, "IMEI-1", 100_000) : await shop.SellAsync(Guid.NewGuid(), 100_000, (variant, 1));
            Assert.True(sold.Status == HttpStatusCode.Created, sold.Body);
            var order = sold.Read<OrderResponse>();
            Assert.Equal(Shop.EndAfter(order.CreatedAt, returnDays), order.ReturnableUntil);
            Assert.Equal((hasStock ? 40_000m : 100_000m, "Refunded"), (order.Lines[0].Profit, (await shop.ReturnPartAsync(order, 1)).Read<OrderResponse>().PaymentStatus));
            Assert.Equal(hasStock ? 1 : 0, await shop.OnHandAsync(variant));
        }
    }

    [Fact]
    public async Task Presets_are_listed_and_unknown_ones_are_refused()
    {
        await using var shop = await Shop.StartAsync();
        Assert.Equal(["Book shop", "Café", "Clothing shop", "Phone shop"], (await shop.GetAsync<List<PresetResponse>>("/api/configuration/presets"))
            .Where(p => p.Kind == PresetKind.Shop).Select(p => p.Name));
        Assert.Equal(HttpStatusCode.NotFound, (await shop.PostAsync("/api/configuration/presets/bakery/draft", new { })).Status);
    }

    [Fact]
    public async Task Settings_have_defaults_change_through_drafts_and_refuse_nonsense()
    {
        await using var shop = await Shop.StartAsync();
        Assert.Equal(new ShopResponse("", "VND", 0, "1,234.56", "Code", "Asia/Ho_Chi_Minh", false, false, false, false, false, false, false, false), await shop.GetAsync<ShopResponse>("/api/shop"));
        var before = await SettingAsync("return-days");
        Assert.Equal("0", before.Value.ToJsonString());

        await shop.Owner.PublishAsync(
            new Change("settings", "shop-name", new { value = "Tiệm sách" }), new Change("settings", "number-format", new { value = "1.234,56" }),
            new Change("settings", "currency-display", new { value = "Symbol" }), new Change("settings", "return-days", new { value = 30 }));
        Assert.Equal(new ShopResponse("Tiệm sách", "VND", 0, "1.234,56", "Symbol", "Asia/Ho_Chi_Minh", false, false, false, false, false, false, false, false), await shop.GetAsync<ShopResponse>("/api/shop"));
        Assert.Equal("30", (await SettingAsync("return-days")).Value.ToJsonString());

        foreach (var (key, value) in new (string, object)[]
        {
            ("return-days", new { value = -1 }), ("return-days", new { value = 1.5 }), ("return-days", new { value = "30" }), ("return-days", new { value = 1, more = 2 }),
            ("return-days", new { }), ("receipt-paper", new { value = "A3" }), ("prices-include-tax", new { value = 1 }), ("shop-name", new { value = new string('x', 101) }),
            ("no-such-setting", new { value = 1 }),
        })
        {
            Assert.Single((await shop.Owner.CreateDraftAsync(new Change("settings", key, value))).Problems);
        }

        await shop.Owner.PublishAsync(new Change("settings", "return-days", null));
        Assert.Equal("0", (await SettingAsync("return-days")).Value.ToJsonString());

        async Task<SettingResponse> SettingAsync(string key) =>
            (await shop.GetAsync<List<SettingResponse>>("/api/configuration/settings")).Single(s => s.Key == key);
    }
}
