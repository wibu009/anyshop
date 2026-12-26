using System.Net;
using System.Text.Json;
using AnyShop.Common.Application.Access;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Catalog.Application.Prices;
using AnyShop.Modules.Catalog.Application.Products;
using AnyShop.Modules.Orders.Application.CounterSales.QuoteSale;
using AnyShop.Modules.Orders.Application.Customers;
using AnyShop.Modules.Orders.Application.Online.QuoteCart;
using AnyShop.Modules.Orders.Application.Orders.GetOrder;

namespace AnyShop.IntegrationTests.Orders;

/// <summary>Prices for groups, for larger quantities and at a location (rule 2.18).</summary>
public sealed class PriceTests : IAsyncLifetime
{
    private const string ResellerPhone = "0912345678";
    private Shop _shop = null!;
    private Guid _product;
    private Guid _small;
    private Guid _large;
    private Guid _book;
    private Guid _group;
    private Guid _reseller;
    private Guid _airport;

    public async ValueTask InitializeAsync()
    {
        _shop = await Shop.StartAsync();
        var type = await _shop.AddTypeAsync("shirt", new { name = "Shirt", trackingMode = "Quantity", attributes = Array.Empty<object>(), options = new[] { new { key = "size", name = "Size", values = new[] { "S", "L" } } } });
        var made = (await _shop.PostAsync("/api/products", new { productTypeId = type.Id, name = "Tee", sku = "TEE", price = 100_000, options = new { size = new[] { "S", "L" } } })).Read<ProductResponse>();
        (_product, _small, _large) = (made.Id, made.Variants[0].Id, made.Variants[1].Id);
        _book = await _shop.AddBookAsync(price: 80_001, stock: 100);
        _airport = await _shop.AddLocationAsync();
        foreach (var (variant, location) in new[] { (_small, _shop.LocationId), (_large, _shop.LocationId), (_small, _airport), (_large, _airport) })
        {
            Assert.Equal(HttpStatusCode.Created, (await _shop.ReceiveAsync(variant, 100, 40_000, locationId: location)).Status);
        }

        (_group, _reseller) = (Guid.NewGuid(), Guid.NewGuid());
        await OkAsync(PutAsync($"/api/customer-groups/{_group}", new { name = "Resellers", percent = 10 }));
        await OkAsync(PutAsync($"/api/customers/{_reseller}", new { name = "Minh", phone = ResellerPhone, creditLimit = 0, groupId = _group }));
    }

    public ValueTask DisposeAsync() => _shop.DisposeAsync();

    [Fact]
    public async Task Everybody_pays_the_lowest_price_that_fits()
    {
        await SaveAsync(new { variantId = _small, from = 10, price = 90_000 }, new { variantId = _large, from = 10, price = 95_000 }, new { variantId = _small, groupId = _group, price = 85_000 },
            new { variantId = _small, groupId = _group, from = 20, price = 80_000 }, new { variantId = _small, locationId = _airport, price = 130_000 });
        // Ten shirts are ten shirts, whatever their size.
        Assert.Equal([100_000m, 100_000m], await PricesAsync(null, null, (_small, 4), (_large, 5)));
        Assert.Equal([90_000m, 95_000m], await PricesAsync(null, null, (_small, 4), (_large, 6)));
        // The group has its own price for the small one, and 10 percent less for everything else. 80,001 is rounded.
        Assert.Equal([85_000m, 90_000m, 72_001m], await PricesAsync(_reseller, null, (_small, 1), (_large, 1), (_book, 1)));
        Assert.Equal([80_000m], await PricesAsync(_reseller, null, (_small, 20)));
        // At the airport it costs more, unless somebody has a better price.
        Assert.Equal([130_000m, 100_000m], await PricesAsync(null, _airport, (_small, 1), (_large, 1)));
        Assert.Equal([85_000m], await PricesAsync(_reseller, _airport, (_small, 1)));
        Assert.Equal((_small, 130_000m), Assert.Single(await _shop.GetAsync<List<ShelfPrice>>($"/api/shelf-prices?locationId={_airport}")) is var shelf ? (shelf.VariantId, shelf.Price) : default);

        var id = Guid.NewGuid();
        object Sale(decimal total) => new { id, locationId = _shop.LocationId, expectedTotal = total, customerId = _reseller, lines = new[] { new { variantId = _small, quantity = 1 } } };
        Assert.Equal("total_changed", (await _shop.PostAsync("/api/counter-sales", Sale(100_000))).ErrorCode);
        var sold = await _shop.PostAsync("/api/counter-sales", Sale(85_000));
        Assert.True(sold.Status == HttpStatusCode.Created, sold.Body);
        // Whoever exchanges it pays the same prices again.
        var order = sold.Read<OrderResponse>();
        var other = await _shop.PostAsync("/api/exchanges", new
        {
            id = Guid.NewGuid(), orderId = id, returnedLines = new[] { new { orderLineId = order.Lines[0].Id, quantity = 1, condition = "Resellable" } }, lines = new[] { new { variantId = _large, quantity = 1 } }, expectedDifference = 5_000,
        });
        Assert.True(other.Status == HttpStatusCode.Created, other.Body);

        // Without the group, the prices are gone and the orders stay.
        await OkAsync(_shop.PostAsync($"/api/customer-groups/{_group}/remove", new { }));
        await OkAsync(_shop.PostAsync($"/api/customer-groups/{_group}/remove", new { }));
        Assert.Equal([100_000m], await PricesAsync(_reseller, null, (_small, 1)));
        Assert.Equal((3, 85_000m), ((await SavedAsync()).Count, (await _shop.GetOrderAsync(id)).Total));
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task The_web_shop_shows_quantities_and_no_group()
    {
        await _shop.OpenWebShopAsync(withBankAccount: false);
        await SaveAsync(new { variantId = _small, from = 10, price = 90_000 }, new { variantId = _small, from = 5, price = 95_000 }, new { variantId = _small, from = 20, price = 97_000 }, new { variantId = _small, groupId = _group, price = 85_000 },
            new { variantId = _small, locationId = _shop.LocationId, price = 130_000 });
        await _shop.Database.ExecuteAsync("UPDATE products SET is_online = true");
        var slug = (await _shop.GetAsync<List<ProductResponse>>("/api/products")).Single(p => p.Id == _product).Slug;
        var shown = (await _shop.GetAsync<JsonElement>($"/api/web-shop/products/{slug}")).GetProperty("variants")[0];
        Assert.Equal("100000", shown.GetProperty("price").GetString());
        Assert.Equal(["5 95000", "10 90000"], shown.GetProperty("steps").EnumerateArray().Select(s => $"{s.GetProperty("from").GetString()} {s.GetProperty("price").GetString()}"));

        object Cart(decimal quantity) => new { lines = new[] { new { variantId = _small, quantity } }, delivery = "Pickup" };
        async Task<decimal> TotalAsync(string path, object body) => (await _shop.PostAsync(path, body)).Read<CartResponse>().Total;
        Assert.Equal((400_000m, 475_000m), (await TotalAsync("/api/web-shop/cart", Cart(4)), await TotalAsync("/api/web-shop/cart", Cart(5))));
        // Anybody can type the number of a reseller, so only the staff get these prices with it.
        await _shop.PlaceOkAsync(100_000, [(_small, 1)], "Pickup", phone: ResellerPhone);
        Assert.Equal(85_000, await TotalAsync("/api/online-orders/quote", new { lines = new[] { new { variantId = _small, quantity = 1 } }, delivery = "Pickup", phone = ResellerPhone }));
        var order = WebShopClient.NewOrder(85_000, [(_small, 1)], "Pickup", phone: ResellerPhone);
        var body = JsonSerializer.SerializeToNode(order.Body, JsonSerializerOptions.Web)!.AsObject();
        body["source"] = "Phone";
        var written = await _shop.PostAsync("/api/online-orders", body);
        Assert.True(written.Status == HttpStatusCode.Created, written.Body);

        // Another size for the same person has the same prices.
        var line = (await _shop.GetOrderAsync(order.Id)).Lines[0].Id;
        async Task<decimal> ChangedAsync(Guid orderId, Guid lineId) => (await _shop.PostAsync("/api/exchanges/quote", new
        {
            orderId, returnedLines = new[] { new { orderLineId = lineId, quantity = 1, condition = "Resellable" } }, lines = new[] { new { variantId = _large, quantity = 1 } },
        })).Read<JsonElement>().GetProperty("sale").GetProperty("lines")[0].GetProperty("unitPrice").GetString() is { } text ? decimal.Parse(text, System.Globalization.CultureInfo.InvariantCulture) : 0;
        await OkAsync(_shop.PostAsync($"/api/online-orders/{order.Id}/hand-over", new { expectedAmount = 85_000 }));
        Assert.Equal(90_000, await ChangedAsync(order.Id, line));
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task The_percentage_counts_until_the_group_has_enough_for_its_own_price()
    {
        await SaveAsync(new { variantId = _small, groupId = _group, from = 20, price = 80_000 });
        Assert.Equal([90_000m], await PricesAsync(_reseller, null, (_small, 19)));
        Assert.Equal([80_000m], await PricesAsync(_reseller, null, (_small, 20)));
    }

    /// <summary>The slip says what the table owes in the end, whoever stands at the counter.</summary>
    [Fact]
    public async Task A_table_pays_the_prices_of_the_shelf()
    {
        await _shop.SetAsync("uses-tabs", true);
        await SaveAsync(new { variantId = _small, from = 2, price = 50_000 }, new { variantId = _small, locationId = _airport, price = 130_000 });
        var lines = new[] { new { variantId = _small, quantity = 3 } };
        var asked = (await _shop.PostAsync("/api/counter-sales/quote", new { locationId = _airport, customerId = _reseller, isForTable = true, lines })).Read<QuoteResponse>();
        Assert.Equal(390_000, asked.Total);
        var tabId = Guid.NewGuid();
        await OkAsync(_shop.PostAsync("/api/tabs/rounds", new { id = Guid.NewGuid(), tabId, locationId = _airport, name = "5", lines }));
        var tab = (await _shop.GetAsync<JsonElement>($"/api/tabs?locationId={_airport}")).EnumerateArray().Single();
        var owed = new { tabId, locationId = _airport, lines = new[] { new { variantId = _small, quantity = 3, tabLineId = tab.GetProperty("lines")[0].GetProperty("id").GetGuid() } } };
        Assert.Equal(390_000, (await _shop.PostAsync("/api/counter-sales/quote", owed)).Read<QuoteResponse>().Total);
    }

    [Fact]
    public async Task Prices_are_checked()
    {
        foreach (var wrong in new object[]
        {
            new { variantId = _small, price = 1 }, new { variantId = _small, from = 1, price = 1 }, new { variantId = _small, from = 1.5, price = 1 }, new { variantId = _small, from = -1, price = 1 }, new { variantId = _small, from = 2, price = 0.5 }, new { variantId = _small, from = 2 },
            new { variantId = _small, locationId = _airport, from = 2, price = 1 }, new { variantId = _small, locationId = _airport, groupId = _group, price = 1 }, new { variantId = _small, groupId = Guid.NewGuid(), price = 1 },
            new { variantId = _small, locationId = Guid.NewGuid(), price = 1 },
        })
        {
            var reply = await PutAsync($"/api/products/{_product}/prices", new { prices = new[] { wrong } });
            Assert.True(reply.Status == HttpStatusCode.BadRequest, $"{JsonSerializer.Serialize(wrong)}: {reply.Status}");
        }

        var twice = new { variantId = _small, from = 2, price = 1_000 };
        Assert.Equal(HttpStatusCode.BadRequest, (await PutAsync($"/api/products/{_product}/prices", new { prices = new[] { twice, twice with { price = 2_000 } } })).Status);
        Assert.True((await PutAsync($"/api/products/{_product}/prices", new { prices = new[] { twice with { variantId = _book } } })).Status >= HttpStatusCode.BadRequest);
        Assert.Empty(await SavedAsync());
        Assert.Equal(HttpStatusCode.BadRequest, (await PutAsync($"/api/customer-groups/{Guid.NewGuid()}", new { name = "RESELLERS", percent = 5 })).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await PutAsync($"/api/customer-groups/{Guid.NewGuid()}", new { name = "Friends", percent = 100 })).Status);

        // Whoever only sells cannot put a friend into a group.
        var cashier = await _shop.AddStaffAsync([Permission.Sell]);
        Assert.Equal(HttpStatusCode.Forbidden, (await cashier.Client.SendAsync(HttpMethod.Put, $"/api/customers/{Guid.NewGuid()}", new { name = "Friend", phone = "0900000001", groupId = _group })).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await cashier.Client.SendAsync(HttpMethod.Put, $"/api/customer-groups/{_group}", new { name = "Resellers", percent = 90 })).Status);
        Assert.Equal("Resellers", Assert.Single((await cashier.Client.SendAsync(HttpMethod.Get, "/api/customers/find?text=Minh")).Read<List<CustomerMatch>>()).Group);
    }

    [Fact]
    public async Task A_till_without_a_connection_has_the_prices_of_its_location()
    {
        await SaveAsync(new { variantId = _small, locationId = _airport, price = 130_000 }, new { variantId = _small, from = 2, price = 50_000 });
        var till = Guid.NewGuid();
        await OkAsync(_shop.PostAsync("/api/offline-tills", new { id = till, locationId = _airport, name = "Airport" }));
        await _shop.Owner.ConfirmAsync();
        await OkAsync(_shop.PostAsync($"/api/offline-tills/{till}/allow", new { }));
        var items = (await _shop.GetAsync<JsonElement>($"/api/offline-tills/{till}/price-list")).GetProperty("priceList").GetProperty("items").EnumerateArray();
        Assert.Equal("130000", items.Single(i => i.GetProperty("id").GetGuid() == _small).GetProperty("price").GetString());
    }

    private Task<Reply> PutAsync(string path, object body) => _shop.Owner.SendAsync(HttpMethod.Put, path, body);

    private Task SaveAsync(params object[] prices) => OkAsync(PutAsync($"/api/products/{_product}/prices", new { prices }));

    private Task<List<SpecialPriceResponse>> SavedAsync() => _shop.GetAsync<List<SpecialPriceResponse>>($"/api/products/{_product}/prices");

    private static async Task OkAsync(Task<Reply> request)
    {
        var reply = await request;
        Assert.True(reply.Status < HttpStatusCode.BadRequest, reply.Body);
    }

    private async Task<IEnumerable<decimal>> PricesAsync(Guid? customerId, Guid? locationId, params (Guid VariantId, decimal Quantity)[] lines) =>
        (await _shop.PostAsync("/api/counter-sales/quote", new { locationId = locationId ?? _shop.LocationId, customerId, lines = lines.Select(l => new { variantId = l.VariantId, quantity = l.Quantity }) }))
            .Read<QuoteResponse>().Lines.Select(l => l.UnitPrice);
}
