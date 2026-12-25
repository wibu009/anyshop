using AnyShop.Modules.Orders.Application.Online.TrackOrder;
using AnyShop.Common.Application.Access;
using System.Net;
using System.Text.Json;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Orders.Application.CounterSales.QuoteSale;
using AnyShop.Modules.Orders.Application.Orders.GetOrder;

namespace AnyShop.IntegrationTests.Orders;

/// <summary>Rule 2.14: toppings, less ice and notes.</summary>
public sealed class ExtrasTests : IAsyncLifetime
{
    private Shop _shop = null!;
    private Guid _tea;

    public async ValueTask InitializeAsync()
    {
        _shop = await Shop.StartAsync();
        _tea = await _shop.AddTeaAsync();
    }

    public ValueTask DisposeAsync() => _shop.DisposeAsync();

    [Fact]
    public async Task The_server_adds_the_prices_and_the_order_remembers_them()
    {
        var id = Guid.NewGuid();
        object[] lines =
        [
            new { variantId = _tea, quantity = 2, extras = new[] { "topping/pearls", "sugar/less", "topping/jelly" }, note = " Not too cold " },
            new { variantId = _tea, quantity = 1, extras = new[] { "sugar/full" }, discount = new { percent = "10" } },
        ];
        var quote = (await _shop.PostAsync("/api/counter-sales/quote", new { locationId = _shop.LocationId, lines })).Read<QuoteResponse>();
        Assert.Equal([42_000m, 30_000m], quote.Lines.Select(l => l.UnitPrice));
        Assert.Equal(84_000 + 27_000, quote.Total);

        var sold = await SellAsync(id, 111_000, lines);
        Assert.True(sold.Status == HttpStatusCode.Created, sold.Body);
        Assert.Equal("total_changed", (await SellAsync(Guid.NewGuid(), 90_000, lines)).ErrorCode);

        // The same request in another order is the same sale. Another topping is not.
        lines[0] = new { variantId = _tea, quantity = 2, extras = new[] { "topping/jelly", "topping/pearls", "sugar/less" }, note = "Not too cold" };
        Assert.Equal(HttpStatusCode.OK, (await SellAsync(id, 111_000, [.. lines.Reverse()])).Status);
        lines[0] = new { variantId = _tea, quantity = 2, extras = new[] { "topping/pearls", "sugar/less" }, note = "Not too cold" };
        Assert.Equal("request_id_reused", (await SellAsync(id, 111_000, lines)).ErrorCode);

        // Neither a new price nor a new name changes what was sold.
        await _shop.Owner.PublishAsync(new Change("productTypes", "tea-none", new { name = "Tea", trackingMode = "None", attributes = Array.Empty<object>() }));
        var order = await _shop.GetOrderAsync(id);
        Assert.Equal(("Sugar: Less, Topping: Pearls + Jelly", "Not too cold", 42_000m), (order.Lines[0].Options, order.Lines[0].Note, order.Lines[0].UnitPrice));
        Assert.Equal(1, await _shop.CountAsync("orders"));

        var back = (await _shop.ReturnPartAsync(order, 1)).Read<OrderResponse>();
        Assert.Equal(42_000, back.Refunds.Sum(r => r.Amount));
        await _shop.CheckBooksAsync();
    }

    /// <summary>Two guests order the same tea, and the cashier taps it twice.</summary>
    [Fact]
    public async Task Equal_lines_are_fine_at_the_counter_in_an_exchange_and_for_the_staff()
    {
        var tea = new { variantId = _tea, quantity = 1, extras = new[] { "sugar/less" } };
        var id = Guid.NewGuid();
        object[] lines = [tea, tea, new { variantId = _tea, quantity = 2, extras = new[] { "sugar/less" } }];
        Assert.Equal(HttpStatusCode.Created, (await SellAsync(id, 120_000, lines)).Status);
        Assert.Equal(HttpStatusCode.OK, (await SellAsync(id, 120_000, [.. lines.Reverse()])).Status);

        var order = await _shop.GetOrderAsync(id);
        Assert.Equal(3, order.Lines.Count);
        var exchange = await _shop.PostAsync("/api/exchanges", new
        {
            id = Guid.NewGuid(), orderId = id, returnedLines = new[] { new { orderLineId = order.Lines[0].Id, quantity = 1, condition = "Resellable" } },
            lines = new[] { new { variantId = _tea, quantity = 1, extras = new[] { "sugar/full", "topping/jelly" } } }, expectedDifference = 7_000,
        });
        Assert.True(exchange.Status == HttpStatusCode.Created, exchange.Body);

        await _shop.OpenWebShopAsync(withBankAccount: false);
        var juice = await _shop.AddTeaAsync(mode: "Quantity");
        await _shop.ReceiveAsync(juice, 2, 10_000);
        object Written(Guid writtenId, int quantity) => new
        {
            id = writtenId, source = "Phone", delivery = "PickUp", payment = "OnReceipt", trackingToken = WebShopClient.NewToken(), expectedTotal = 30_000 * (1 + quantity), contact = new { name = "Lan", phone = "0912345678" },
            lines = new[] { new { variantId = juice, quantity = 1, extras = new[] { "sugar/less" } }, new { variantId = juice, quantity, extras = new[] { "sugar/less" } } },
        };
        Assert.True((int)(await _shop.PostAsync("/api/online-orders", Written(Guid.NewGuid(), 2))).Status == 409);
        var written = Guid.NewGuid();
        var saved = await _shop.PostAsync("/api/online-orders", Written(written, 1));
        Assert.True((int)saved.Status < 300, saved.Body);
        await _shop.CheckBooksAsync();
        Assert.True((int)(await _shop.PostAsync($"/api/online-orders/{written}/cancel", new { reason = "Test" })).Status < 300);
        Assert.Equal((2, 0), await _shop.StockOfAsync(juice));
        await _shop.CheckBooksAsync();
    }

    /// <summary>The topping belongs to the price, so a discount of the shop and the tax count it.</summary>
    [Fact]
    public async Task Rules_and_tax_count_the_toppings()
    {
        await _shop.Owner.PublishAsync(new Change("rules", "ten", new { name = "Ten", then = new { @do = "percent", percent = 10 } }));
        await _shop.SetAsync("prices-include-tax", false);
        await _shop.Owner.PublishAsync(new Change("productTypes", "tea-none", new
        {
            name = "Tea", trackingMode = "None", taxRate = 8, attributes = Array.Empty<object>(),
            extras = new[] { new { key = "topping", name = "Topping", items = new[] { new { key = "pearls", name = "Pearls", price = 5_000 } } } },
        }));
        var quote = (await _shop.PostAsync("/api/counter-sales/quote", new { locationId = _shop.LocationId, lines = new[] { new { variantId = _tea, quantity = 2, extras = new[] { "topping/pearls" } } } })).Read<QuoteResponse>();
        Assert.Equal((70_000m, 7_000m, 5_040m, 68_040m), (quote.Subtotal, quote.Discount, quote.Tax, quote.Total));
    }

    [Fact]
    public async Task The_preview_shows_every_change_of_the_extras()
    {
        static object Group(string key, decimal price) => new { key, name = key, required = false, most = 1, items = new[] { new { key = "a", name = "A", price } } };
        static Change Type(params object[] extras) => new("productTypes", "tea-none", new { name = "Tea", trackingMode = "None", attributes = Array.Empty<object>(), extras });
        await _shop.Owner.PublishAsync(Type(Group("ice", 0), Group("top", 5_000)));
        var draft = await _shop.Owner.CreateDraftAsync(Type(Group("top", 6_000), Group("ice", 0)));
        var changed = draft.Preview.Single().Lines.Where(l => l.Before != l.After).Select(l => (l.Label, l.Before, l.After));
        Assert.Equal([("Extra top", "top, optional, at most 1: A +5000", "top, optional, at most 1: A +6000"), ("Order of extras", "ice, top", "top, ice")], changed);
    }

    [Fact]
    public async Task What_does_not_fit_is_refused()
    {
        foreach (var (extras, code) in new (string[], string)[]
        {
            ([], "extras_missing"), (["topping/pearls"], "extras_missing"), (["sugar/less", "sugar/full"], "extras_too_many"),
            (["sugar/less", "topping/pearls", "topping/jelly", "topping/cream"], "extras_too_many"), (["sugar/less", "topping/gold"], "extras_changed"),
        })
        {
            Assert.Equal(code, (await SellAsync(Guid.NewGuid(), 30_000, new { variantId = _tea, quantity = 1, extras })).ErrorCode);
        }

        foreach (var line in new object[]
        {
            new { variantId = _tea, quantity = 1, extras = new[] { "sugar/less", "sugar/less" } }, new { variantId = _tea, quantity = 1, extras = new[] { "" } },
            new { variantId = _tea, quantity = 1, extras = new[] { "sugar/less" }, note = new string('x', 201) },
        })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await SellAsync(Guid.NewGuid(), 30_000, line)).Status);
        }

        Assert.Equal(0, await _shop.CountAsync("orders"));
    }

    [Fact]
    public async Task The_web_shop_shows_and_sells_them()
    {
        await _shop.OpenWebShopAsync();
        var juice = await _shop.AddTeaAsync(mode: "Quantity");
        await _shop.ReceiveAsync(juice, 3, 10_000);
        var visitor = _shop.Factory.CreateBrowser();
        var products = (await visitor.SendAsync(HttpMethod.Get, "/api/web-shop/products")).Read<JsonElement>().GetProperty("products").EnumerateArray().ToList();
        // The customer has to choose the sugar first.
        Assert.All(products, p => Assert.Equal(JsonValueKind.Null, p.GetProperty("variantId").ValueKind));
        var page = (await visitor.SendAsync(HttpMethod.Get, $"/api/web-shop/products/{products[0].GetProperty("slug").GetString()}")).Read<JsonElement>();
        Assert.Equal((2, true), (page.GetProperty("extras").GetArrayLength(), page.GetProperty("takesNote").GetBoolean()));

        // Two lines share the three pieces.
        object Cart(int second) => new
        {
            lines = new object[]
            {
                new { variantId = juice, quantity = 2, extras = new[] { "sugar/less", "topping/pearls" }, note = "Cold" }, new { variantId = juice, quantity = second, extras = new[] { "sugar/less" } },
            },
        };
        var cart = (await visitor.SendAsync(HttpMethod.Post, "/api/web-shop/cart", Cart(1))).Read<JsonElement>();
        Assert.Equal(["35000", "30000"], cart.GetProperty("lines").EnumerateArray().Select(l => l.GetProperty("unitPrice").GetString()));
        Assert.Equal(["2", "1"], cart.GetProperty("lines").EnumerateArray().Select(l => l.GetProperty("available").GetString()));
        Assert.Empty(cart.GetProperty("problems").EnumerateArray());
        Assert.Single((await visitor.SendAsync(HttpMethod.Post, "/api/web-shop/cart", Cart(2))).Read<JsonElement>().GetProperty("problems").EnumerateArray());

        var order = WebShopClient.NewOrder(100_000, [], delivery: "PickUp");
        Reply Place(object lines, Guid id) => _shop.Factory.CreateBrowser().SendAsync(HttpMethod.Post, "/api/web-shop/orders", new
        {
            id, lines, delivery = "PickUp", payment = "OnReceipt", trackingToken = order.Token, expectedTotal = 100_000, contact = new { name = "Lan", phone = "0912345678" },
        }).GetAwaiter().GetResult();
        var wanted = new object[]
        {
            new { variantId = juice, quantity = 2, extras = new[] { "sugar/less", "topping/pearls" }, note = "Cold" }, new { variantId = juice, quantity = 1, extras = new[] { "sugar/less" } },
        };
        Assert.Equal("extras_missing", Place(new[] { new { variantId = juice, quantity = 1 } }, Guid.NewGuid()).ErrorCode);
        var placed = Place(wanted, order.Id);
        Assert.True(placed.Status == HttpStatusCode.Created, placed.Body);
        Assert.Equal(HttpStatusCode.OK, Place(wanted, order.Id).Status);
        Assert.Equal(["Sugar: Less, Topping: Pearls", "Sugar: Less"], (await _shop.TrackAsync(order)).Lines.Select(l => l.Options));
        await _shop.CheckBooksAsync();
        Assert.Equal(HttpStatusCode.OK, (await _shop.PostAsync($"/api/online-orders/{order.Id}/hand-over", new { expectedAmount = 100_000 })).Status);
        Assert.Equal(0, await _shop.OnHandAsync(juice));

        // The note can say something personal. A cashier and whoever knows the two numbers on the parcel do not see it.
        var (cashier, packer) = (await _shop.AddStaffAsync([Permission.Sell]), await _shop.AddStaffAsync([Permission.ManageOnlineOrders]));
        Assert.Null((await cashier.Client.SendAsync(HttpMethod.Get, $"/api/orders/{order.Id}")).Read<OrderResponse>().Lines[0].Note);
        Assert.Equal("Cold", (await packer.Client.SendAsync(HttpMethod.Get, $"/api/orders/{order.Id}")).Read<OrderResponse>().Lines[0].Note);
        Assert.Equal("Cold", (await _shop.TrackAsync(order)).Lines[0].Note);
        var fresh = WebShopClient.NewToken();
        var number = (await _shop.GetOrderAsync(order)).Number;
        Assert.Equal(HttpStatusCode.NoContent, (await visitor.SendAsync(HttpMethod.Post, "/api/web-shop/orders/find", new { number, phone = "0912345678", trackingToken = fresh })).Status);
        var found = await visitor.SendAsync(HttpMethod.Post, "/api/web-shop/orders/track", new { token = fresh });
        Assert.True(found.Status == HttpStatusCode.OK && !found.Body.Contains("Cold"), found.Body);
        Assert.Equal("Cold", (await _shop.GetOrderAsync(order)).Lines[0].Note);
        Assert.Equal(HttpStatusCode.OK, (await _shop.PostAsync($"/api/online-orders/{order.Id}/remove-contact", new { })).Status);
        Assert.Null((await _shop.GetOrderAsync(order)).Lines[0].Note);
        await _shop.CheckBooksAsync();
    }

    /// <summary>Every piece has its own line in the order, and no piece may be in two of them.</summary>
    [Fact]
    public async Task Pieces_with_serial_numbers_are_dealt_out_to_the_lines()
    {
        await _shop.OpenWebShopAsync();
        var phone = await _shop.AddTeaAsync(mode: "Serial");
        await _shop.ReceiveSerialsAsync(phone, 10_000, "S1", "S2", "S3");
        var (id, token) = (Guid.NewGuid(), WebShopClient.NewToken());
        var placed = await _shop.Factory.CreateBrowser().SendAsync(HttpMethod.Post, "/api/web-shop/orders", new
        {
            id, delivery = "PickUp", payment = "OnReceipt", trackingToken = token, expectedTotal = 95_000, contact = new { name = "Lan", phone = "0912345678" },
            lines = new object[] { new { variantId = phone, quantity = 2, extras = new[] { "sugar/less" } }, new { variantId = phone, quantity = 1, extras = new[] { "sugar/less", "topping/pearls" } } },
        });
        Assert.True(placed.Status == HttpStatusCode.Created, placed.Body);
        Assert.Equal(3, (await _shop.GetOrderAsync(id)).Lines.Select(l => l.Serial).Distinct().Count());
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task Nonsense_in_the_configuration_is_a_problem()
    {
        static object Type(params object[] extras) => new { name = "Tea", trackingMode = "None", attributes = Array.Empty<object>(), extras };
        var good = new { key = "a", name = "A", price = 0m };
        foreach (var (group, message) in new (object, string)[]
        {
            (new { key = "ice", name = "Ice", items = Array.Empty<object>() }, "needs 1 to 50"), (new { key = "ice", name = "Ice", most = 0, items = new[] { good } }, "can have 1 to 50"),
            (new { key = "ice", name = "Ice", items = new[] { good, good } }, "appears twice"), (new { key = "ice", name = "Ice", items = new[] { good with { price = -1 } } }, "cannot be negative"),
            (new { key = "ice", name = "Ice", items = new[] { good with { price = 0.5m } } }, "price"), (new { key = "Ice!", name = "Ice", items = new[] { good } }, "key"),
        })
        {
            var draft = await _shop.Owner.CreateDraftAsync(new Change("productTypes", "bad", Type(group)));
            Assert.Contains(draft.Problems, p => p.Message.Contains(message, StringComparison.Ordinal));
            await _shop.Owner.DraftActionAsync(draft, "discard");
        }
    }

    private Task<Reply> SellAsync(Guid id, decimal expectedTotal, params object[] lines) =>
        _shop.PostAsync("/api/counter-sales", new { id, locationId = _shop.LocationId, expectedTotal, lines, discountReason = "Test" });
}
