using System.Net;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Common.Application.Access;
using AnyShop.Modules.Catalog.Application.Products;
using AnyShop.Modules.Inventory.Application.Counts;
using AnyShop.Modules.Inventory.Application.Stock.GetBatches;
using AnyShop.Modules.Inventory.Application.Stock.GetStockLevels;
using AnyShop.Modules.Inventory.Application.Stock.GetStockMovements;
using AnyShop.Modules.Inventory.Application.Suppliers;
using AnyShop.Modules.Inventory.Application.Transfers.GetTransfers;
using AnyShop.Modules.Orders.Application.Orders.GetOrder;
using AnyShop.Modules.Orders.Application.Tabs;

namespace AnyShop.IntegrationTests.Inventory;

/// <summary>The milestone 36 acceptance check: what expires first is sold first, and nobody sells what has expired (rule 2.16).</summary>
public sealed class BatchTests : IAsyncLifetime
{
    private const decimal Price = 20_000;
    private Shop _shop = null!;
    private Guid _milk;

    public async ValueTask InitializeAsync()
    {
        _shop = await Shop.StartAsync();
        _milk = await AddAsync("food", new { name = "Food", trackingMode = "Batch", attributes = Array.Empty<object>() }, "Milk");
    }

    public ValueTask DisposeAsync() => _shop.DisposeAsync();

    [Fact]
    public async Task What_expires_first_is_sold_first_and_nothing_after_its_day()
    {
        await ArriveAsync((3, "LATE", 30), (3, "SOON", 2), (2, "", 40));
        var order = await SellAsync(4);
        Assert.Equal([("LATE", 2m), ("", 2m)], (await LeftAsync()).Select(b => (b.Code, b.OnHand)));
        // Two of them come back, one after the other, and each goes where it came from.
        foreach (var expected in new[] { 1m, 2m })
        {
            Assert.Equal(HttpStatusCode.Created, (await _shop.ReturnPartAsync(order, 1)).Status);
            Assert.Equal(expected, (await LeftAsync()).Single(b => b.Code == "SOON").OnHand);
        }

        // Its day is still a good day.
        await SkipAsync(2);
        await SellAsync(1);
        Assert.Equal(1, (await LeftAsync()).Single(b => b.Code == "SOON").OnHand);
        await SkipAsync(1);
        var expired = (await LeftAsync()).First();
        Assert.Equal(("SOON", 1m, -1), (expired.Code, expired.OnHand, expired.DaysLeft));
        Assert.Equal(5, await _shop.OnHandAsync(_milk));
        var refused = await _shop.SellAsync(Guid.NewGuid(), 5 * Price, (_milk, 5));
        Assert.Equal("insufficient_stock", refused.ErrorCode);
        Assert.Contains("4", refused.Body);
        await SellAsync(4);
        Assert.Equal("insufficient_stock", (await _shop.SellAsync(Guid.NewGuid(), Price, (_milk, 1))).ErrorCode);

        // It is there until somebody throws it away, and only as much as there is of it.
        Assert.Equal("insufficient_stock", (await WriteOffAsync(2, expired.Id)).ErrorCode);
        Assert.True((await WriteOffAsync(1, expired.Id)).Status < HttpStatusCode.BadRequest);
        Assert.Equal((0m, 0), (await _shop.OnHandAsync(_milk), (await LeftAsync()).Count));

        // The maker calls the batch back, long after the last carton was sold.
        var recalled = Assert.Single(await _shop.GetAsync<List<BatchResponse>>("/api/stock-batches?code=soo"));
        Assert.Equal(0, recalled.OnHand);
        var who = await OrdersAsync(recalled.Id);
        Assert.Contains((order.Id, 3m), who.Select(o => (o.OrderId, o.Quantity)));
        Assert.Equal(2, who.Count);
        Assert.Contains((await _shop.GetAsync<List<MovementResponse>>("/api/stock-movements")), m => m.Batch?.Code == "SOON" && m.Reason == "WriteOff");
        await CheckAsync();
    }

    [Fact]
    public async Task Goods_with_batches_arrive_with_a_good_date()
    {
        var book = await _shop.AddBookAsync();
        foreach (var line in new object[]
        {
            new { variantId = _milk, quantity = 1, unitCost = 1 }, new { variantId = _milk, quantity = 1, unitCost = 1, expiresOn = Day(-1) }, new { variantId = _milk, quantity = 1, unitCost = 1, expiresOn = "0026-01-01" },
            new { variantId = _milk, quantity = 1, unitCost = 1, expiresOn = Day(1), batch = new string('x', 51) }, new { variantId = book, quantity = 1, unitCost = 1, expiresOn = Day(5) }, new { variantId = book, quantity = 1, unitCost = 1, batch = "A" },
        })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await ReceiveAsync(line)).Status);
        }

        Assert.Equal(HttpStatusCode.BadRequest, (await ReceiveAsync(Line(1, "A", 5), Line(2, " A ", 5))).Status);
        Assert.Equal(0, await _shop.CountAsync("stock_movements"));
        // What arrives today and expires today can be sold today.
        await ArriveAsync((1, "A", 0));
        await SellAsync(1);
        var body = new { id = Guid.NewGuid(), locationId = _shop.LocationId, reason = "Lost", lines = new[] { new { variantId = book, quantity = 1, batchId = Guid.NewGuid() } } };
        Assert.Equal(HttpStatusCode.BadRequest, (await _shop.PostAsync("/api/stock-write-offs", body)).Status);
        await CheckAsync();
    }

    [Fact]
    public async Task Two_customers_never_get_the_same_carton()
    {
        await ArriveAsync((2, "A", 5), (1, "B", 9));
        var replies = await _shop.Database.OverlapAsync($"SELECT 1 FROM variants WHERE id = '{_milk}' FOR UPDATE",
            () => _shop.SellAsync(Guid.NewGuid(), 2 * Price, (_milk, 2)), () => _shop.SellAsync(Guid.NewGuid(), 2 * Price, (_milk, 2)));
        Assert.Equal([HttpStatusCode.Created, HttpStatusCode.Conflict], replies.Select(r => r.Status).Order());
        Assert.Equal([("B", 1m)], (await LeftAsync()).Select(b => (b.Code, b.OnHand)));
        await CheckAsync();
    }

    [Fact]
    public async Task An_online_order_never_gets_expired_goods()
    {
        var device = await _shop.OpenWebShopAsync();
        await ArriveAsync((2, "SOON", 1), (1, "LATE", 30));
        var order = await _shop.PlaceOkAsync(2 * Price, [(_milk, 2)], "Pickup");
        await SkipAsync(2, device);
        // One good carton is left, and the order holds two.
        Assert.Equal(HttpStatusCode.Conflict, (await _shop.PostAsync($"/api/online-orders/{order.Id}/hand-over", new { expectedAmount = 2 * Price })).Status);
        Assert.Equal("insufficient_stock", (await _shop.SellAsync(Guid.NewGuid(), Price, (_milk, 1))).ErrorCode);
        await ArriveAsync((1, "NEW", 30));
        var handedOver = await _shop.PostAsync($"/api/online-orders/{order.Id}/hand-over", new { expectedAmount = 2 * Price });
        Assert.True(handedOver.Status == HttpStatusCode.OK, handedOver.Body);
        Assert.Equal([("SOON", 2m)], (await LeftAsync()).Select(b => (b.Code, b.OnHand)));
        await CheckAsync();
    }

    [Fact]
    public async Task Goods_keep_their_date_on_the_way()
    {
        await ArriveAsync((2, "SOON", 3), (3, "LATE", 30));
        var elsewhere = await _shop.AddLocationAsync();
        var id = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.Created, (await _shop.PostAsync("/api/stock-transfers", new { id, fromId = _shop.LocationId, toId = elsewhere, lines = new[] { new { variantId = _milk, quantity = 4 } } })).Status);
        var line = (await _shop.GetAsync<List<TransferResponse>>("/api/stock-transfers")).Single(t => t.Id == id).Lines[0].Id;
        // The first ones expire on the way, and one carton broke.
        await SkipAsync(5);
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync($"/api/stock-transfers/{id}/receive", new { arrived = new[] { new { lineId = line, quantity = 3 } } })).Status);
        Assert.Equal([("LATE", 1m), ("SOON", 2m)], (await LeftAsync()).Where(b => b.LocationId == elsewhere).Select(b => (b.Code, b.OnHand)).Order());
        Assert.Equal(1, (await LeftAsync()).Single(b => b.LocationId == _shop.LocationId).OnHand);
        await CheckAsync();
    }

    /// <summary>Nobody weighs every spoon (rule 2.15), so a kitchen can use more than ever arrived.</summary>
    [Fact]
    public async Task What_a_kitchen_uses_too_much_is_filled_up_by_the_next_delivery()
    {
        var sugar = await AddAsync("pantry", new { name = "Pantry", trackingMode = "Batch", isIngredient = true, unit = "Kilogram", attributes = Array.Empty<object>() }, "Sugar", 0);
        var coffee = await _shop.AddCoffeeAsync();
        var recipe = await _shop.Owner.SendAsync(HttpMethod.Put, "/api/recipes", new { variantId = coffee, items = new[] { new { ingredientId = sugar, amount = "0.02" } } });
        Assert.True(recipe.Status < HttpStatusCode.BadRequest, recipe.Body);
        await ReceiveOkAsync(new { variantId = sugar, quantity = "0.05", unitCost = 20_000, batch = "A", expiresOn = Day(3) });
        await _shop.SellOkAsync(coffee, 5, 150_000);
        Assert.Equal([(null, -0.05m)], (await LeftAsync(sugar)).Select(b => (b.ExpiresOn, b.OnHand)));
        await ReceiveOkAsync(new { variantId = sugar, quantity = "1", unitCost = 20_000, batch = "B", expiresOn = Day(9) });
        Assert.Equal([("B", 0.95m)], (await LeftAsync(sugar)).Select(b => (b.Code, b.OnHand)));
        await CheckAsync();
    }

    [Fact]
    public async Task A_count_an_exchange_and_a_supplier_move_the_right_batch()
    {
        await ArriveAsync((3, "SOON", 3), (3, "LATE", 30));
        await CountAsync(5);
        Assert.Equal([("LATE", 3m), ("SOON", 2m)], (await LeftAsync()).Select(b => (b.Code, b.OnHand)).Order());
        await CountAsync(7);
        Assert.Equal([("LATE", 5m), ("SOON", 2m)], (await LeftAsync()).Select(b => (b.Code, b.OnHand)).Order());

        // Three out: two SOON and one LATE. Three come back, and two others go out in the same exchange.
        var order = await SellAsync(3);
        var exchange = await _shop.PostAsync("/api/exchanges", new
        {
            id = Guid.NewGuid(), orderId = order.Id, expectedDifference = -Price, lines = new[] { new { variantId = _milk, quantity = 2 } },
            returnedLines = new[] { new { orderLineId = order.Lines[0].Id, quantity = 3, condition = "Resellable" } },
        });
        Assert.True(exchange.Status == HttpStatusCode.Created, exchange.Body);
        Assert.Equal([("LATE", 5m)], (await LeftAsync()).Select(b => (b.Code, b.OnHand)));
        // What the customer took in the exchange comes back as well.
        var second = (await OrdersAsync(await BatchOfAsync("SOON"))).First(o => o.OrderId != order.Id).OrderId;
        Assert.Equal(HttpStatusCode.Created, (await _shop.ReturnPartAsync(await _shop.GetOrderAsync(second), 2)).Status);
        Assert.Equal([("LATE", 5m), ("SOON", 2m)], (await LeftAsync()).Select(b => (b.Code, b.OnHand)).Order());

        var supplier = (await _shop.PostAsync("/api/suppliers", new { name = "Farm" })).Read<SupplierResponse>().Id;
        var back = await _shop.PostAsync("/api/supplier-returns", new { id = Guid.NewGuid(), supplierId = supplier, locationId = _shop.LocationId, lines = new[] { new { variantId = _milk, quantity = 4, batchId = await BatchOfAsync("LATE") } } });
        Assert.Equal(HttpStatusCode.NoContent, back.Status);
        Assert.Equal([("LATE", 1m), ("SOON", 2m)], (await LeftAsync()).Select(b => (b.Code, b.OnHand)).Order());
        await CheckAsync();
    }

    /// <summary>Rule 5.22: they can always pay for what they had.</summary>
    [Fact]
    public async Task Guests_who_drank_it_on_its_last_day_pay_after_midnight()
    {
        await _shop.SetAsync("uses-tabs", true);
        await ArriveAsync((2, "SOON", 0), (2, "LATE", 30));
        var table = Guid.NewGuid();
        Task<Reply> OrderAsync(decimal quantity) => _shop.PostAsync("/api/tabs/rounds", new { id = Guid.NewGuid(), tabId = table, locationId = _shop.LocationId, name = "1", lines = new[] { new { variantId = _milk, quantity } } });
        Assert.Equal(HttpStatusCode.NoContent, (await OrderAsync(2)).Status);
        await SkipAsync(1);
        // What expired yesterday is not brought to anybody today.
        Assert.Equal("insufficient_stock", (await OrderAsync(3)).ErrorCode);
        var line = (await _shop.GetAsync<List<TabResponse>>($"/api/tabs?locationId={_shop.LocationId}")).Single().Lines[0].Id;
        var paid = await _shop.PostAsync("/api/counter-sales", new { id = Guid.NewGuid(), tabId = table, locationId = _shop.LocationId, expectedTotal = 2 * Price, lines = new[] { new { variantId = _milk, quantity = 2, tabLineId = line } } });
        Assert.True(paid.Status == HttpStatusCode.Created, paid.Body);
        Assert.Equal([("LATE", 2m)], (await LeftAsync()).Select(b => (b.Code, b.OnHand)));
        await CheckAsync();
    }

    [Fact]
    public async Task The_web_shop_does_not_know_expired_goods()
    {
        var device = await _shop.OpenWebShopAsync();
        await ArriveAsync((3, "SOON", 1), (1, "LATE", 30));
        await SkipAsync(2, device);
        var refused = await _shop.PlaceAsync(WebShopClient.NewOrder(2 * Price, [(_milk, 2)], "Pickup"));
        Assert.Equal("insufficient_stock", refused.ErrorCode);
        var cart = await _shop.PostAsync("/api/web-shop/cart", new { lines = new[] { new { variantId = _milk, quantity = 2 } }, delivery = "Pickup" });
        Assert.Contains("at most 1 of", cart.Body);
        await _shop.PlaceOkAsync(Price, [(_milk, 1)], "Pickup");
        Assert.Contains("sold out", (await _shop.PostAsync("/api/web-shop/cart", new { lines = new[] { new { variantId = _milk, quantity = 1 } }, delivery = "Pickup" })).Body);
        Assert.Equal((4m, 1m, 3m), (await _shop.GetAsync<List<StockLevelResponse>>("/api/stock-levels")).Single(l => l.VariantId == _milk) is var level ? (level.OnHand, level.Reserved, level.Expired) : default);

        // The expired ones can go back to the supplier, but not the one that the order gets.
        var supplier = (await _shop.PostAsync("/api/suppliers", new { name = "Farm" })).Read<SupplierResponse>().Id;
        async Task<Reply> SendBackAsync(decimal quantity, string code) =>
            await _shop.PostAsync("/api/supplier-returns", new { id = Guid.NewGuid(), supplierId = supplier, locationId = _shop.LocationId, lines = new[] { new { variantId = _milk, quantity, batchId = await BatchOfAsync(code) } } });
        Assert.Equal("insufficient_stock", (await SendBackAsync(1, "LATE")).ErrorCode);
        Assert.Equal(HttpStatusCode.NoContent, (await SendBackAsync(3, "SOON")).Status);
        await CheckAsync();
    }

    [Fact]
    public async Task A_sale_without_a_connection_took_what_was_good_on_its_day()
    {
        var till = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync("/api/offline-tills", new { id = till, locationId = _shop.LocationId, name = "Van" })).Status);
        await _shop.Owner.ConfirmAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync($"/api/offline-tills/{till}/allow", new { })).Status);
        await ArriveAsync((1, "SOON", 0), (1, "LATE", 30));
        await Task.Delay(50);
        var (at, owner) = (_shop.Factory.Clock.GetUtcNow(), (await _shop.GetAsync<System.Text.Json.JsonElement>("/api/auth/me")).GetProperty("id").GetGuid());
        await SkipAsync(1);
        var synced = await _shop.PostAsync("/api/offline-sales", new
        {
            id = Guid.NewGuid(), tillId = till, number = "T1-000001", soldAt = at, soldBy = owner, pricesFrom = at, pricesIncludeTax = true, cashShiftId = _shop.ShiftId, total = Price,
            lines = new[] { new { variantId = _milk, quantity = 1, unitPrice = Price, taxRate = 0 } },
        });
        Assert.True(synced.Status == HttpStatusCode.NoContent, synced.Body);
        Assert.Equal([("LATE", 1m)], (await LeftAsync()).Select(b => (b.Code, b.OnHand)));
        await CheckAsync();
    }

    /// <summary>A count can find goods where none ever arrived. Nobody knows their date, and an old empty box must not give them one.</summary>
    [Fact]
    public async Task Goods_without_a_date_do_not_expire_on_the_way()
    {
        var elsewhere = await _shop.AddLocationAsync();
        await ArriveAsync((1, "OLD", 1));
        await MoveAsync(_shop.LocationId, elsewhere, 1);
        Assert.Equal(HttpStatusCode.Created, (await WriteOffAsync(1, (await LeftAsync()).Single().Id, elsewhere)).Status);
        await SkipAsync(3);
        await CountAsync(5);
        await MoveAsync(_shop.LocationId, elsewhere, 4);
        Assert.Equal([(1m, null), (4m, null)], (await LeftAsync()).Select(b => (b.OnHand, b.ExpiresOn)).Order());
        var order = await SellAsync(1);
        Assert.Equal(HttpStatusCode.Created, (await _shop.ReturnPartAsync(order, 1)).Status);
        await SellAsync(1);
        await CheckAsync();
    }

    [Fact]
    public async Task A_wrong_date_is_corrected_everywhere()
    {
        var elsewhere = await _shop.AddLocationAsync();
        await ArriveAsync((3, "A", 5000), (1, "B", 9));
        await _shop.PostAsync("/api/stock-write-offs", new { id = Guid.NewGuid(), locationId = _shop.LocationId, reason = "Lost", lines = new[] { new { variantId = _milk, quantity = 1, batchId = await BatchOfAsync("B") } } });
        await MoveAsync(_shop.LocationId, elsewhere, 1);
        var (id, atB) = ((await LeftAsync()).First(b => b.LocationId == _shop.LocationId).Id, Day(9));
        Task<Reply> CorrectAsync(HttpClient who, string code, string expiresOn) => who.SendAsync(HttpMethod.Put, $"/api/stock-batches/{id}", new { code, expiresOn });
        Assert.Equal("batch_exists", (await CorrectAsync(_shop.Owner, "B", atB)).ErrorCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await CorrectAsync(_shop.Owner, "A", "0001-01-01")).Status);
        var stranger = await _shop.AddStaffAsync([Permission.AdjustStock, Permission.ViewOrders, Permission.Sell], locationId: await _shop.AddLocationAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await CorrectAsync(stranger.Client, "A", Day(-1))).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.Client.SendAsync(HttpMethod.Get, $"/api/stock-batches/{id}/orders")).Status);
        Assert.Equal("[]", (await stranger.Client.SendAsync(HttpMethod.Get, "/api/stock-batches?code=a")).Body);
        Assert.Equal(HttpStatusCode.NoContent, (await CorrectAsync(_shop.Owner, "A1", Day(-1))).Status);
        Assert.All(await LeftAsync(), b => Assert.Equal(("A1", -1), (b.Code, b.DaysLeft)));
        Assert.Equal("insufficient_stock", (await _shop.SellAsync(Guid.NewGuid(), Price, (_milk, 1))).ErrorCode);
        Assert.Equal(1, await _shop.CountAsync("audit_entries", "action = 'batch.corrected'"));
        await CheckAsync();
    }

    private async Task<Guid> AddAsync(string key, object type, string name, decimal price = Price)
    {
        var added = await _shop.AddTypeAsync(key, type);
        var reply = await _shop.PostAsync("/api/products", new { productTypeId = added.Id, name, sku = name.ToUpperInvariant(), price, isOnline = price > 0 });
        Assert.True(reply.Status == HttpStatusCode.Created, reply.Body);
        return reply.Read<ProductResponse>().Variants.Single().Id;
    }

    /// <summary>The time zone of the test shop is the one of its settings, so a day in the middle is safe.</summary>
    private string Day(int days) => TimeZoneInfo.ConvertTimeBySystemTimeZoneId(_shop.Factory.Clock.GetUtcNow(), "Asia/Ho_Chi_Minh").AddDays(days).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    private object Line(decimal quantity, string batch, int days) => new { variantId = _milk, quantity, unitCost = 10_000, batch, expiresOn = Day(days) };

    private Task<Reply> ReceiveAsync(params object[] lines) => _shop.PostAsync("/api/goods-receipts", new { id = Guid.NewGuid(), locationId = _shop.LocationId, lines });

    private async Task ReceiveOkAsync(params object[] lines)
    {
        var reply = await ReceiveAsync(lines);
        Assert.True(reply.Status == HttpStatusCode.Created, reply.Body);
    }

    private Task ArriveAsync(params (decimal Quantity, string Batch, int Days)[] lines) => ReceiveOkAsync([.. lines.Select(l => Line(l.Quantity, l.Batch, l.Days))]);

    private Task<OrderResponse> SellAsync(decimal quantity) => _shop.SellOkAsync(_milk, quantity, quantity * Price);

    private async Task SkipAsync(int days, SoftwareAuthenticator? device = null)
    {
        _shop.Factory.Clock.Skip(TimeSpan.FromDays(days));
        var signedIn = await (device is null ? _shop.Owner.SignInAsync(ShopFactory.OwnerEmail, ShopFactory.OwnerPassword) : _shop.Owner.SignInAsync(device));
        Assert.True(signedIn.Status == HttpStatusCode.NoContent, signedIn.Body);
    }

    private Task<Reply> WriteOffAsync(decimal quantity, Guid batchId, Guid? locationId = null) =>
        _shop.PostAsync("/api/stock-write-offs", new { id = Guid.NewGuid(), locationId = locationId ?? _shop.LocationId, reason = "Damaged", lines = new[] { new { variantId = _milk, quantity, batchId } } });

    private async Task MoveAsync(Guid fromId, Guid toId, decimal quantity)
    {
        var id = Guid.NewGuid();
        var sent = await _shop.PostAsync("/api/stock-transfers", new { id, fromId, toId, lines = new[] { new { variantId = _milk, quantity } } });
        Assert.True(sent.Status == HttpStatusCode.Created, sent.Body);
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync($"/api/stock-transfers/{id}/receive", new { })).Status);
    }

    private async Task<IReadOnlyList<BatchOrder>> OrdersAsync(Guid batchId)
    {
        var found = await _shop.GetAsync<BatchOrders>($"/api/stock-batches/{batchId}/orders");
        Assert.Equal(found.Total, found.Orders.Count);
        Assert.Empty((await _shop.GetAsync<BatchOrders>($"/api/stock-batches/{batchId}/orders?skip={found.Total}")).Orders);
        return found.Orders;
    }

    private async Task CountAsync(decimal counted)
    {
        var count = (await _shop.PostAsync("/api/stock-counts", new { id = Guid.NewGuid(), locationId = _shop.LocationId, variantIds = new[] { _milk } })).Read<CountResponse>().Id;
        Assert.Equal(HttpStatusCode.OK, (await _shop.Owner.SendAsync(HttpMethod.Put, $"/api/stock-counts/{count}/lines", new { lines = new[] { new { variantId = _milk, counted } } })).Status);
        Assert.Equal(HttpStatusCode.OK, (await _shop.PostAsync($"/api/stock-counts/{count}/post", new { })).Status);
    }

    private Task<List<BatchResponse>> LeftAsync(Guid? variantId = null) => _shop.GetAsync<List<BatchResponse>>($"/api/stock-batches?variantId={variantId ?? _milk}");

    private Task<Guid> BatchOfAsync(string code) => _shop.Database.QueryAsync<Guid>($"SELECT id FROM stock_batches WHERE code = '{code}'");

    /// <summary>ops/check.sql compares the batches with their ledger and with the levels.</summary>
    private Task CheckAsync() => _shop.CheckBooksAsync();
}
