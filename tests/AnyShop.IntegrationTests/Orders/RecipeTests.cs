using System.Net;
using System.Text.Json;
using AnyShop.Common.Application.Access;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Catalog.Application.Products;
using AnyShop.Modules.Catalog.Application.Recipes;
using AnyShop.Modules.Orders.Application.Orders.GetOrder;
using AnyShop.Modules.Orders.Application.Tabs;

namespace AnyShop.IntegrationTests.Orders;

/// <summary>Rule 2.15: a milk tea takes tea, milk and pearls out of the stock, and the shop knows what it costs.</summary>
public sealed class RecipeTests : IAsyncLifetime
{
    private Shop _shop = null!;
    private Guid _tea;
    private Guid _milk;
    private Guid _pearls;

    public async ValueTask InitializeAsync()
    {
        _shop = await Shop.StartAsync();
        _tea = await _shop.AddTeaAsync();
        (_milk, _pearls) = (await _shop.AddIngredientAsync("Milk (ml)"), await _shop.AddIngredientAsync("Pearls (g)"));
        await _shop.ReceiveAsync(_milk, 1_000, 30);
        await _shop.ReceiveAsync(_pearls, 500, 40);
        await SaveAsync(new { variantId = _tea, items = new[] { new { ingredientId = _milk, amount = 150 } } });
        await SaveAsync(new { productTypeId = await TypeAsync("tea-none"), extraId = "topping/pearls", items = new[] { new { ingredientId = _pearls, amount = 50 } } });
    }

    public ValueTask DisposeAsync() => _shop.DisposeAsync();

    [Fact]
    public async Task A_sale_takes_the_ingredients_and_knows_its_cost()
    {
        var order = await SellAsync(100_000, Tea(2, "topping/pearls"), Tea(1));
        Assert.Equal([6_500m, 4_500m], order.Lines.Select(l => l.UnitCost));
        Assert.Equal((550, 400), (await _shop.OnHandAsync(_milk), await _shop.OnHandAsync(_pearls)));
        // One movement for each ingredient, with its own cost.
        Assert.Equal(1, await _shop.CountAsync("stock_movements", $"variant_id = '{_milk}' AND reason = 'Sale' AND quantity = -450 AND unit_cost = 30 AND source_id = '{order.Id}'"));

        // A new recipe and a new cost count for later sales only.
        await SaveAsync(new { variantId = _tea, items = new[] { new { ingredientId = _milk, amount = 100 } } });
        Assert.Equal(6_500, (await _shop.GetOrderAsync(order.Id)).Lines[0].UnitCost);
        Assert.Equal(3_000, (await SellAsync(30_000, Tea(1))).Lines[0].UnitCost);

        // The drink comes back, but the milk does not, so the shop has lost it.
        var back = (await _shop.ReturnPartAsync(order, 1)).Read<OrderResponse>();
        Assert.Equal("Damaged", back.Returns.Single().Lines.Single().Condition);
        Assert.Equal(450, await _shop.OnHandAsync(_milk));
        await _shop.CheckBooksAsync();
    }

    /// <summary>Nobody weighs every spoon, so an empty carton in the books never stops a sale.</summary>
    [Fact]
    public async Task Missing_ingredients_never_stop_a_sale()
    {
        await SellAsync(300_000, Tea(10));
        Assert.Equal(-500, await _shop.OnHandAsync(_milk));
        await _shop.ReceiveAsync(_milk, 1_000, 32);
        Assert.Equal(500, await _shop.OnHandAsync(_milk));
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task Tables_and_online_orders_take_them_when_the_guest_gets_the_bill_or_the_drink()
    {
        await _shop.OpenWebShopAsync();
        await _shop.SetAsync("uses-tabs", true);
        var table = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync("/api/tabs/rounds", new { id = Guid.NewGuid(), tabId = table, locationId = _shop.LocationId, name = "1", lines = new[] { Tea(1, "topping/pearls") } })).Status);
        Assert.Equal(1_000, await _shop.OnHandAsync(_milk));
        // The menu has no pearls any more, and this guest still got them.
        await _shop.Owner.PublishAsync(new Change("productTypes", "tea-none", new { name = "Tea", trackingMode = "None", attributes = Array.Empty<object>() }));
        var line = (await _shop.GetAsync<List<TabResponse>>($"/api/tabs?locationId={_shop.LocationId}")).Single().Lines.Single();
        var paid = await _shop.PostAsync("/api/counter-sales", new { id = Guid.NewGuid(), tabId = table, locationId = _shop.LocationId, expectedTotal = 35_000, lines = new[] { new { variantId = _tea, quantity = 1, tabLineId = line.Id } } });
        Assert.True(paid.Status == HttpStatusCode.Created, paid.Body);
        Assert.Equal((6_500m, 850, 450), (paid.Read<OrderResponse>().Lines[0].UnitCost!.Value, await _shop.OnHandAsync(_milk), await _shop.OnHandAsync(_pearls)));

        var order = await _shop.PlaceOkAsync(60_000, [(_tea, 2)], delivery: "PickUp");
        Assert.Equal(850, await _shop.OnHandAsync(_milk));
        await _shop.CheckBooksAsync();
        Assert.Equal(HttpStatusCode.OK, (await _shop.PostAsync($"/api/online-orders/{order.Id}/hand-over", new { expectedAmount = 60_000 })).Status);
        Assert.Equal(550, await _shop.OnHandAsync(_milk));
        await _shop.CheckBooksAsync();
    }

    /// <summary>A sale of tea and a receipt of milk lock the same goods. Neither loses what the other did.</summary>
    [Fact]
    public async Task Sales_and_receipts_at_the_same_time_add_up()
    {
        var replies = await _shop.Database.OverlapAsync($"SELECT 1 FROM variants WHERE id = '{_milk}' FOR UPDATE",
            () => _shop.PostAsync("/api/counter-sales", new { id = Guid.NewGuid(), locationId = _shop.LocationId, expectedTotal = 30_000, lines = new[] { Tea(1) } }),
            () => _shop.ReceiveAsync(_milk, 100, 30),
            () => _shop.PostAsync("/api/counter-sales", new { id = Guid.NewGuid(), locationId = _shop.LocationId, expectedTotal = 30_000, lines = new[] { Tea(1) } }));
        Assert.All(replies, r => Assert.True(r.Status == HttpStatusCode.Created, r.Body));
        Assert.Equal(800, await _shop.OnHandAsync(_milk));
        await _shop.CheckBooksAsync();
    }

    /// <summary>The order says what it costs when it is placed, and exactly that leaves the stock later.</summary>
    [Fact]
    public async Task An_online_order_keeps_its_ingredients_and_their_cost()
    {
        await _shop.OpenWebShopAsync();
        await _shop.Owner.PublishAsync(new Change("productTypes", "tea-none", new { name = "Tea", trackingMode = "None", attributes = Array.Empty<object>() }));
        var order = await _shop.PlaceOkAsync(60_000, [(_tea, 2)], delivery: "PickUp");
        await _shop.ReceiveAsync(_milk, 1_000, 50);
        await SaveAsync(new { variantId = _tea, items = new[] { new { ingredientId = _pearls, amount = 10 } } });
        Assert.Equal(HttpStatusCode.OK, (await _shop.PostAsync($"/api/online-orders/{order.Id}/hand-over", new { expectedAmount = 60_000 })).Status);
        Assert.Equal((1_700, 500), (await _shop.OnHandAsync(_milk), await _shop.OnHandAsync(_pearls)));
        Assert.Equal(1, await _shop.CountAsync("stock_movements", $"variant_id = '{_milk}' AND reason = 'Sale' AND quantity = -300 AND unit_cost = 30"));
        Assert.Equal(4_500, (await _shop.GetOrderAsync(order.Id)).Lines[0].UnitCost);
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task An_exchange_and_a_repeated_sale_take_them_once()
    {
        var sale = new { id = Guid.NewGuid(), locationId = _shop.LocationId, expectedTotal = 30_000, lines = new[] { Tea(1) } };
        var order = (await _shop.PostAsync("/api/counter-sales", sale)).Read<OrderResponse>();
        Assert.True((int)(await _shop.PostAsync("/api/counter-sales", sale)).Status < 300);
        Assert.Equal(850, await _shop.OnHandAsync(_milk));
        var exchange = new
        {
            id = Guid.NewGuid(), orderId = order.Id, returnedLines = new[] { new { orderLineId = order.Lines[0].Id, quantity = 1, condition = "Resellable" } },
            lines = new[] { Tea(1, "topping/pearls") }, expectedDifference = 5_000,
        };
        for (var i = 0; i < 2; i++)
        {
            var reply = await _shop.PostAsync("/api/exchanges", exchange);
            Assert.True((int)reply.Status < 300, reply.Body);
        }

        Assert.Equal((700, 450), (await _shop.OnHandAsync(_milk), await _shop.OnHandAsync(_pearls)));
        await _shop.CheckBooksAsync();
    }

    /// <summary>A sale that waits for a new recipe takes the new ingredients too.</summary>
    [Fact]
    public async Task A_recipe_that_changes_during_a_sale_never_stops_it()
    {
        // No recipe has it yet, so the sale has not locked it when the recipe changes.
        var sugar = await _shop.AddIngredientAsync("Sugar (g)");
        var replies = await _shop.Database.OverlapInOrderAsync($"SELECT 1 FROM variants WHERE id = '{_tea}' FOR UPDATE",
            () => _shop.Owner.SendAsync(HttpMethod.Put, "/api/recipes", new { variantId = _tea, items = new[] { new { ingredientId = _milk, amount = 100 }, new { ingredientId = sugar, amount = 5 } } }),
            () => _shop.PostAsync("/api/counter-sales", new { id = Guid.NewGuid(), locationId = _shop.LocationId, expectedTotal = 30_000, lines = new[] { Tea(1) } }));
        Assert.All(replies, r => Assert.True((int)r.Status < 300, r.Body));
        Assert.Equal((900, -5), (await _shop.OnHandAsync(_milk), await _shop.OnHandAsync(sugar)));
        await _shop.CheckBooksAsync();
    }

    /// <summary>Otherwise every sale of the tea would ask for the serial number of its milk.</summary>
    [Fact]
    public async Task The_way_of_counting_stays_while_a_recipe_needs_it()
    {
        async Task<string> ProblemAsync(string key, object value)
        {
            var draft = await _shop.Owner.CreateDraftAsync(new Change("productTypes", key, value));
            return string.Join(' ', draft.Problems.Select(p => p.Message));
        }

        var sugar = await _shop.AddIngredientAsync("Sugar (g)");
        await _shop.AddTypeAsync("syrup", new { name = "Syrup", isIngredient = true, attributes = Array.Empty<object>() });
        var reply = await _shop.PostAsync("/api/products", new { productTypeId = await TypeAsync("syrup"), name = "Syrup", sku = "SY", price = 0 });
        var syrup = reply.Read<ProductResponse>().Variants.Single().Id;
        var serial = new { name = "Syrup", trackingMode = "Serial", attributes = Array.Empty<object>() };
        Assert.Equal("", await ProblemAsync("syrup", serial));
        await SaveAsync(new { variantId = _tea, items = new[] { new { ingredientId = syrup, amount = 5 }, new { ingredientId = sugar, amount = 5 } } });
        Assert.Contains("have a recipe or are in one", await ProblemAsync("syrup", serial));
        Assert.Contains("have a recipe or are in one", await ProblemAsync("tea-none", new { name = "Tea", trackingMode = "Quantity", attributes = Array.Empty<object>() }));
        await SaveAsync(new { variantId = _tea, items = Array.Empty<object>() });
        Assert.Equal("", await ProblemAsync("syrup", serial));
    }

    /// <summary>The guest has the cookies already, so the table can pay for them (rule 5.22).</summary>
    [Fact]
    public async Task A_table_pays_for_what_became_an_ingredient()
    {
        await _shop.SetAsync("uses-tabs", true);
        await _shop.AddTypeAsync("cookie", new { name = "Cookie", attributes = Array.Empty<object>() });
        var reply = await _shop.PostAsync("/api/products", new { productTypeId = await TypeAsync("cookie"), name = "Cookie", sku = "CO", price = 10_000, isOnline = false });
        var cookie = reply.Read<ProductResponse>().Variants.Single().Id;
        await _shop.ReceiveAsync(cookie, 5, 4_000);
        var table = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync("/api/tabs/rounds", new { id = Guid.NewGuid(), tabId = table, locationId = _shop.LocationId, name = "4", lines = new[] { new { variantId = cookie, quantity = 2 } } })).Status);
        var product = (await _shop.GetAsync<List<ProductResponse>>("/api/products")).Single(p => p.Name == "Cookie");
        Assert.Equal(HttpStatusCode.OK, (await _shop.Owner.SendAsync(HttpMethod.Put, $"/api/products/{product.Id}", new { name = "Cookie", description = "", isOnline = false, imageIds = Array.Empty<Guid>() })).Status);
        await _shop.Owner.PublishAsync(new Change("productTypes", "cookie", new { name = "Cookie", isIngredient = true, attributes = Array.Empty<object>() }));

        Assert.Equal("is_ingredient", (await _shop.SellAsync(Guid.NewGuid(), 10_000, (cookie, 1))).ErrorCode);
        var line = (await _shop.GetAsync<List<TabResponse>>($"/api/tabs?locationId={_shop.LocationId}")).Single().Lines.Single();
        var paid = await _shop.PostAsync("/api/counter-sales", new { id = Guid.NewGuid(), tabId = table, locationId = _shop.LocationId, expectedTotal = 20_000, lines = new[] { new { variantId = cookie, quantity = 2, tabLineId = line.Id } } });
        Assert.True(paid.Status == HttpStatusCode.Created, paid.Body);
        Assert.Equal(3, await _shop.OnHandAsync(cookie));
        await _shop.CheckBooksAsync();
    }

    /// <summary>1,000 grams of sugar for 18,500: one gram costs less than the smallest coin.</summary>
    [Fact]
    public async Task Ingredients_can_be_received_with_the_cost_of_all_of_it()
    {
        var sugar = await _shop.AddIngredientAsync("Sugar (g)");
        Task<Reply> ReceiveAsync(object line) => _shop.PostAsync("/api/goods-receipts", new { id = Guid.NewGuid(), locationId = _shop.LocationId, lines = new[] { line } });
        Assert.Equal(HttpStatusCode.Created, (await ReceiveAsync(new { variantId = sugar, quantity = 1_000, totalCost = 18_500 })).Status);
        await SaveAsync(new { variantId = _tea, items = new[] { new { ingredientId = sugar, amount = 7 } } });
        Assert.Equal(129.5m, (await SellAsync(30_000, Tea(1))).Lines[0].UnitCost);
        foreach (var line in new object[]
        {
            new { variantId = sugar, quantity = 1, totalCost = 5, unitCost = 5 }, new { variantId = sugar, quantity = 1, totalCost = -5 }, new { variantId = sugar, quantity = 1, totalCost = 0.5m }, new { variantId = sugar, quantity = 0, totalCost = 5 },
        })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await ReceiveAsync(line)).Status);
        }

        await _shop.CheckBooksAsync();
    }

    /// <summary>30,000 grams for 100.00 dollars would become a debt of 99.99.</summary>
    [Fact]
    public async Task A_total_that_cannot_be_written_down_exactly_is_refused()
    {
        await using var shop = await Shop.StartAsync(new() { ["Shop:Currency"] = "USD" });
        var sugar = await shop.AddIngredientAsync("Sugar (g)");
        Task<Reply> ReceiveAsync(decimal quantity, decimal totalCost) =>
            shop.PostAsync("/api/goods-receipts", new { id = Guid.NewGuid(), locationId = shop.LocationId, lines = new[] { new { variantId = sugar, quantity, totalCost } } });
        Assert.Contains("too little to write it down exactly", (await ReceiveAsync(30_000, 100)).Body);
        Assert.Equal(HttpStatusCode.Created, (await ReceiveAsync(1_000, 3.33m)).Status);
        await shop.CheckBooksAsync();
    }

    [Fact]
    public async Task Nobody_sells_an_ingredient()
    {
        await _shop.OpenWebShopAsync();
        Assert.Equal("is_ingredient", (await _shop.Owner.SendAsync(HttpMethod.Get, $"/api/counter-sales/scan?locationId={_shop.LocationId}&code={await SkuAsync("Milk (ml)")}")).ErrorCode);
        Assert.DoesNotContain("Milk (ml)", (await _shop.Factory.CreateBrowser().SendAsync(HttpMethod.Get, "/api/web-shop/products")).Body);
        Assert.Equal("is_ingredient", (await _shop.SellAsync(Guid.NewGuid(), 0, (_milk, 1))).ErrorCode);
        Assert.NotEqual(HttpStatusCode.Created, (await _shop.PlaceAsync(WebShopClient.NewOrder(0, [(_milk, 1)], delivery: "PickUp"))).Status);
        var product = (await _shop.GetAsync<List<ProductResponse>>("/api/products")).Single(p => p.Name == "Milk (ml)");
        Assert.Contains("isOnline", (await _shop.Owner.SendAsync(HttpMethod.Put, $"/api/products/{product.Id}", new { name = product.Name, description = "", isOnline = true, imageIds = Array.Empty<Guid>() })).Body);

        // What customers see cannot become an ingredient, and only something that is counted can be one.
        var draft = await _shop.Owner.CreateDraftAsync(new Change("productTypes", "book", new { name = "Book", isIngredient = true, attributes = new[] { new { key = "a1", name = "Author", kind = "Text", required = true } } }));
        await _shop.AddBookAsync();
        Assert.Contains("become ingredients", (await _shop.Owner.DraftActionAsync(draft, "approve")).Body + (await _shop.Owner.DraftActionAsync(draft, "publish")).Body
            + (await _shop.Owner.CreateDraftAsync(new Change("productTypes", "book", new { name = "Book", isIngredient = true, attributes = new[] { new { key = "a1", name = "Author", kind = "Text", required = true } } }))).Problems.FirstOrDefault()?.Message);
        var wrong = await _shop.Owner.CreateDraftAsync(new Change("productTypes", "x", new { name = "X", isIngredient = true, trackingMode = "None", attributes = Array.Empty<object>() }));
        Assert.Contains("counted by quantity", Assert.Single(wrong.Problems).Message);
    }

    [Fact]
    public async Task Nonsense_recipes_are_refused()
    {
        var (phone, book, coffee) = (await _shop.AddPhoneAsync(10_000, "S-1"), await _shop.AddBookAsync(), await _shop.AddCoffeeAsync());
        object Item(Guid id, decimal amount = 1) => new { ingredientId = id, amount };
        foreach (var (body, code) in new (object, string)[]
        {
            (new { variantId = book, items = new[] { Item(_milk) } }, "not_made"), (new { variantId = _tea, items = new[] { Item(phone) } }, "not_an_ingredient"),
            (new { variantId = _tea, items = new[] { Item(coffee) } }, "not_an_ingredient"), (new { variantId = _tea, items = new[] { Item(Guid.NewGuid()) } }, "not_found"),
            (new { productTypeId = await TypeAsync("tea-none"), extraId = "topping/gold", items = new[] { Item(_milk) } }, "not_found"),
        })
        {
            Assert.Equal(code, (await _shop.Owner.SendAsync(HttpMethod.Put, "/api/recipes", body)).ErrorCode);
        }

        foreach (var body in new object[]
        {
            new { variantId = _tea, items = new[] { Item(_milk, 0) } }, new { variantId = _tea, items = new[] { Item(_milk, 1.5m) } }, new { variantId = _tea, items = new[] { Item(_milk), Item(_milk) } },
            new { variantId = _tea }, new { items = new[] { Item(_milk) } },
        })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await _shop.Owner.SendAsync(HttpMethod.Put, "/api/recipes", body)).Status);
        }

        var cashier = await _shop.AddStaffAsync([Permission.Sell]);
        Assert.Equal(HttpStatusCode.Forbidden, (await cashier.Client.SendAsync(HttpMethod.Put, "/api/recipes", new { variantId = _tea, items = Array.Empty<object>() })).Status);
        var product = (await _shop.GetAsync<List<ProductResponse>>("/api/products")).Single(p => p.Name == "Milk tea");
        var recipes = await _shop.GetAsync<List<RecipeResponse>>($"/api/products/{product.Id}/recipes");
        Assert.Equal([(_tea, null, 150m), (null, "topping/pearls", 50m)], recipes.OrderBy(r => r.ExtraId, StringComparer.Ordinal).Select(r => (r.VariantId, r.ExtraId, r.Items.Single().Amount)));
    }

    private async Task<string> SkuAsync(string name) => (await _shop.GetAsync<List<ProductResponse>>("/api/products")).Single(p => p.Name == name).Variants.Single().Sku;

    private object Tea(decimal quantity, params string[] extras) => new { variantId = _tea, quantity, extras = (string[])["sugar/less", .. extras] };

    private async Task<Guid> TypeAsync(string key) => (await _shop.GetAsync<List<JsonElement>>("/api/product-types")).Single(t => t.GetProperty("key").GetString() == key).GetProperty("id").GetGuid();

    private async Task SaveAsync(object recipe)
    {
        var reply = await _shop.Owner.SendAsync(HttpMethod.Put, "/api/recipes", recipe);
        Assert.True(reply.Status == HttpStatusCode.NoContent, reply.Body);
    }

    private async Task<OrderResponse> SellAsync(decimal expectedTotal, params object[] lines)
    {
        var reply = await _shop.PostAsync("/api/counter-sales", new { id = Guid.NewGuid(), locationId = _shop.LocationId, expectedTotal, lines });
        Assert.True(reply.Status == HttpStatusCode.Created, reply.Body);
        return reply.Read<OrderResponse>();
    }
}
