using System.Net;
using System.Text.Json;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Domain;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Orders.Application.Offline.GetOfflineSales;
using AnyShop.Modules.Orders.Application.Offline.GetPriceList;
using AnyShop.Modules.Orders.Application.Offline.GetTills;
using AnyShop.Modules.Orders.Application.Online.GetOnlineOrders;
using AnyShop.Modules.Orders.Domain.Pricing;

namespace AnyShop.IntegrationTests.Orders;

/// <summary>Sales at a till without a connection (rules 8.1 to 8.5 and edge case 11).</summary>
public sealed class OfflineSaleTests : IAsyncLifetime
{
    private readonly Guid _till = Guid.NewGuid();
    private Shop _shop = null!;
    private Guid _owner;
    private int _number;

    public async ValueTask InitializeAsync()
    {
        _shop = await Shop.StartAsync();
        _owner = (await _shop.GetAsync<JsonElement>("/api/auth/me")).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync("/api/offline-tills", new { id = _till, locationId = _shop.LocationId, name = "Front desk" })).Status);
        await _shop.Owner.ConfirmAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync($"/api/offline-tills/{_till}/allow", new { })).Status);
    }

    public ValueTask DisposeAsync() => _shop.DisposeAsync();

    [Fact]
    public async Task A_sale_without_a_connection_becomes_an_order_like_any_other_and_only_once()
    {
        var book = await _shop.AddBookAsync(stock: 5);
        var soldAt = Now();
        _shop.Factory.Clock.Skip(TimeSpan.FromHours(2));
        var sale = Sale([Line(book, 2)], 160_000, soldAt: soldAt);
        var replies = await _shop.Database.OverlapAsync($"SELECT 1 FROM variants WHERE id = '{book}' FOR UPDATE",
            async () => await SyncAsync(sale), async () => await SyncAsync(sale));
        Assert.All(replies, r => Assert.Equal(HttpStatusCode.NoContent, r.Status));
        Assert.Equal(HttpStatusCode.NoContent, (await SyncAsync(sale)).Status);
        Assert.Equal("request_id_reused", (await SyncAsync(sale with { Total = 1 })).ErrorCode);

        var order = await _shop.GetOrderAsync(sale.Id);
        Assert.Equal(("T1-000001", 160_000m, "Paid", "Completed", 160_000m), (order.Number, order.Total, order.PaymentStatus, order.Status, order.Payments.Single().Amount));
        Assert.Equal(50_000, order.Lines[0].UnitCost);
        Assert.True((order.CreatedAt - soldAt).Duration() < TimeSpan.FromSeconds(1));
        Assert.Equal(3, await _shop.OnHandAsync(book));
        Assert.Equal(160_000, (await _shop.GetShiftAsync()).Cash.Sales);
        Assert.Empty(await SalesAsync(open: true));
        Assert.Single(await SalesAsync(open: false));

        // It can come back like any other sale.
        Assert.Equal(HttpStatusCode.Created, (await _shop.ReturnPartAsync(order, 1)).Status);
        await _shop.CheckBooksAsync();
    }

    /// <summary>Rule 2.13: there is no stock that could become negative, so nobody has to look at it.</summary>
    [Fact]
    public async Task A_coffee_that_was_sold_without_a_connection_needs_no_review()
    {
        var coffee = await _shop.AddCoffeeAsync();
        var sale = Sale([Line(coffee, 3, unitPrice: 30_000)], 90_000);
        Assert.Equal(HttpStatusCode.NoContent, (await SyncAsync(sale)).Status);
        Assert.Empty(await SalesAsync(open: true));
        // The guest has it already, so nobody makes it again (rule 5.23).
        Assert.Equal(0, (await _shop.GetAsync<JsonElement>($"/api/making?locationId={_shop.LocationId}")).GetArrayLength());
        Assert.Equal(0, await _shop.CountAsync("stock_movements"));
        await _shop.CheckBooksAsync();
    }

    /// <summary>Rule 2.14: the till adds the toppings, and the server checks them like a price.</summary>
    [Fact]
    public async Task Toppings_that_were_sold_without_a_connection_are_checked()
    {
        var tea = await _shop.AddTeaAsync();
        object Tea(decimal unitPrice, params string[] extras) => new { variantId = tea, quantity = 1, unitPrice, taxRate = 0, extras, note = "Hot" };
        var list = (await _shop.GetAsync<JsonElement>($"/api/offline-tills/{_till}/price-list")).GetProperty("priceList").GetProperty("items").EnumerateArray().Single(i => i.GetProperty("id").GetGuid() == tea);
        Assert.Equal((2, false), (list.GetProperty("extras").GetArrayLength(), list.GetProperty("hasStock").GetBoolean()));

        var right = Sale([Tea(35_000, "sugar/less", "topping/pearls")], 35_000);
        Assert.Equal(HttpStatusCode.NoContent, (await SyncAsync(right)).Status);
        Assert.Empty(await SalesAsync(open: true));
        Assert.Equal(("Sugar: Less, Topping: Pearls", "Hot"), ((await _shop.GetOrderAsync(right.Id)).Lines[0].Options, (await _shop.GetOrderAsync(right.Id)).Lines[0].Note));

        // Two guests with the same tea.
        Assert.Empty((await SyncOkAsync(Sale([Tea(30_000, "sugar/less"), Tea(30_000, "sugar/less")], 60_000))).Problems);
        Assert.Contains("the price is 35000", Problem(await SyncOkAsync(Sale([Tea(30_000, "sugar/less", "topping/pearls")], 30_000))));
        Assert.Contains("does not fit", Problem(await SyncOkAsync(Sale([Tea(30_000, "sugar/less", "topping/gone")], 30_000))));
    }

    /// <summary>Rule 2.15: only what the guest really got counts, not every topping that the shop has.</summary>
    [Fact]
    public async Task Ingredients_of_a_sale_without_a_connection_leave_the_stock()
    {
        var tea = await _shop.AddTeaAsync();
        var (milk, pearls) = (await _shop.AddIngredientAsync("Milk"), await _shop.AddIngredientAsync("Pearls"));
        await _shop.ReceiveAsync(milk, 1_000, 30);
        await _shop.ReceiveAsync(pearls, 500, 40);
        var typeId = (await _shop.GetAsync<List<JsonElement>>("/api/product-types")).Single(t => t.GetProperty("key").GetString() == "tea-none").GetProperty("id").GetGuid();
        foreach (var recipe in new object[]
        {
            new { variantId = tea, items = new[] { new { ingredientId = milk, amount = 150 } } }, new { productTypeId = typeId, extraId = "topping/pearls", items = new[] { new { ingredientId = pearls, amount = 50 } } },
        })
        {
            Assert.Equal(HttpStatusCode.NoContent, (await _shop.Owner.SendAsync(HttpMethod.Put, "/api/recipes", recipe)).Status);
        }

        var soldAt = Now();
        _shop.Factory.Clock.Skip(TimeSpan.FromHours(1));
        var count = Guid.NewGuid();
        Assert.True((int)(await _shop.PostAsync("/api/stock-counts", new { id = count, locationId = _shop.LocationId, variantIds = new[] { pearls } })).Status < 300);
        var entered = await _shop.Owner.SendAsync(HttpMethod.Put, $"/api/stock-counts/{count}/lines", new { lines = new[] { new { variantId = pearls, counted = 490 } } });
        Assert.True((int)entered.Status < 300, entered.Body);
        var posted = await _shop.PostAsync($"/api/stock-counts/{count}/post", new { });
        Assert.True((int)posted.Status < 300, posted.Body);

        object Tea(decimal unitPrice, params string[] extras) => new { variantId = tea, quantity = 1, unitPrice, taxRate = 0, extras };
        var plain = Sale([Tea(30_000, "sugar/less")], 30_000, soldAt: soldAt);
        Assert.Equal(HttpStatusCode.NoContent, (await SyncAsync(plain)).Status);
        Assert.Empty(await SalesAsync(open: true));
        Assert.Equal((4_500m, 850), ((await _shop.GetOrderAsync(plain.Id)).Lines[0].UnitCost!.Value, await _shop.OnHandAsync(milk)));
        Assert.Contains("Pearls: it was counted after this sale", Problem(await SyncOkAsync(Sale([Tea(35_000, "sugar/less", "topping/pearls")], 35_000, soldAt: soldAt))));
        Assert.Equal((700, 440), (await _shop.OnHandAsync(milk), await _shop.OnHandAsync(pearls)));
        await _shop.CheckBooksAsync();
    }

    /// <summary>Rule 8.1: the customer has paid, so the server writes down what happened and says what does not fit.</summary>
    [Fact]
    public async Task What_the_customer_paid_counts_and_every_difference_is_shown()
    {
        var book = await _shop.AddBookAsync(stock: 9);
        await _shop.ChangePriceAsync(book, 90_000);
        var cheap = await SyncOkAsync(Sale([Line(book, 1)], 80_000));
        Assert.Equal((80_000m, "Paid"), ((await _shop.GetOrderAsync(cheap.Id)).Total, (await _shop.GetOrderAsync(cheap.Id)).PaymentStatus));
        Assert.Contains("sold for 80000, but the price is 90000", Problem(cheap));

        var wrong = await SyncOkAsync(Sale([Line(book, 1, 90_000)], 85_000));
        var order = await _shop.GetOrderAsync(wrong.Id);
        Assert.Equal((90_000m, 85_000m, "PartiallyPaid"), (order.Total, order.Payments.Single().Amount, order.PaymentStatus));
        Assert.Contains("paid 85000, but the products add up to 90000", Problem(wrong));

        await _shop.SetAsync("max-discount-percent", 10);
        Assert.Contains("more than 10%", Problem(await SyncOkAsync(Sale([Line(book, 1, 90_000)], 45_000) with { Discount = new Discount(50, null) })));

        Assert.Contains("too old", Problem(await SyncOkAsync(Sale([Line(book, 1, 90_000)], 90_000) with { PricesFrom = Now().AddDays(-3) })));
        var future = await SyncOkAsync(Sale([Line(book, 1, 90_000)], 90_000, soldAt: Now().AddDays(400)));
        Assert.Contains("The clock of the till is wrong", Problem(future));
        Assert.True((await _shop.GetOrderAsync(future.Id)).CreatedAt <= Now().AddMinutes(1));

        // Another sale used the number on the receipt already, because the till forgot it.
        var taken = await SyncOkAsync(Sale([Line(book, 1, 90_000)], 90_000) with { Number = "T1-000001" });
        Assert.Contains("T1-000001 on the receipt belongs to another sale", Problem(taken));
        Assert.StartsWith("C-", (await _shop.GetOrderAsync(taken.Id)).Number);

        Assert.Equal(6, (await SalesAsync(open: true)).Count);
        foreach (var sale in await SalesAsync(open: true))
        {
            Assert.Equal("sale_recorded", (await ReviewAsync(sale.Id, isReal: false, "Wrong")).ErrorCode);
            Assert.Equal(HttpStatusCode.NoContent, (await ReviewAsync(sale.Id, isReal: true)).Status);
        }

        Assert.Empty(await SalesAsync(open: true));
        await _shop.CheckBooksAsync();
    }

    /// <summary>Edge case 11, and rule 8.2: the stock can go below zero, and somebody decides about the online order.</summary>
    [Fact]
    public async Task A_sale_can_take_what_an_online_order_holds()
    {
        await _shop.OpenWebShopAsync(withBankAccount: false);
        var book = await _shop.AddBookAsync(stock: 1);
        var online = await _shop.PlaceOkAsync(80_000, [(book, 1)]);
        Assert.False((await OnlineAsync()).MissesGoods);

        var sale = await SyncOkAsync(Sale([Line(book, 1)], 80_000));
        Assert.Contains("online orders wait for 1 more than there is", Problem(sale));
        Assert.Equal((0, 1), await _shop.StockOfAsync(book));
        Assert.True((await OnlineAsync()).MissesGoods);
        Assert.Equal(HttpStatusCode.Conflict, (await _shop.PostAsync("/api/shipments", new { id = Guid.NewGuid(), orderId = online.Id, carrier = "X" })).Status);
        await _shop.CheckBooksAsync();

        var second = await SyncOkAsync(Sale([Line(book, 2)], 160_000));
        Assert.Contains("the stock is -2 now", Problem(second));
        Assert.Equal("insufficient_stock", (await _shop.SellAsync(Guid.NewGuid(), 80_000, (book, 1))).ErrorCode);

        // More goods arrive, so the online order can be sent after all.
        await _shop.ReceiveAsync(book, 3, 50_000);
        Assert.False((await OnlineAsync()).MissesGoods);
        await _shop.SendAsync(online);
        Assert.Equal((0, 0), await _shop.StockOfAsync(book));
        await _shop.CheckBooksAsync();
    }

    /// <summary>Rule 8.3: both sales stay, and the piece leaves the stock once.</summary>
    [Fact]
    public async Task The_same_serial_number_sold_twice_is_kept_and_shown()
    {
        var phone = await _shop.AddPhoneAsync(5_000_000, "A1", "A2");
        await _shop.SellSerialAsync(phone, "A1", 5_000_000);
        var twice = await SyncOkAsync(Sale([Line(phone, 1, 5_000_000, "a1")], 5_000_000));
        Assert.Contains("serial number A1: it was not in stock here, so it may have been sold twice", Problem(twice));
        Assert.Equal((1, 5_000_000m), (await _shop.OnHandAsync(phone), (await _shop.GetOrderAsync(twice.Id)).Total));

        var stranger = await SyncOkAsync(Sale([Line(phone, 1, 5_000_000, "Z9")], 5_000_000));
        Assert.Contains("serial number Z9: the shop never received this piece", Problem(stranger));
        Assert.Equal("Z9", (await _shop.GetOrderAsync(stranger.Id)).Lines[0].Serial);
        Assert.Equal(1, await _shop.OnHandAsync(phone));

        // The customers bring them back. The money goes back, and the stock does not change (rule 8.7).
        Assert.Equal(HttpStatusCode.Created, (await _shop.ReturnPartAsync(await _shop.GetOrderAsync(twice.Id), 1)).Status);
        Assert.Equal(HttpStatusCode.Created, (await _shop.ReturnPartAsync(await _shop.GetOrderAsync(stranger.Id), 1)).Status);
        Assert.Equal(1, await _shop.OnHandAsync(phone));

        await _shop.OpenWebShopAsync(withBankAccount: false);
        await _shop.PlaceOkAsync(5_000_000, [(phone, 1)]);
        var held = await SyncOkAsync(Sale([Line(phone, 1, 5_000_000, "A2")], 5_000_000));
        Assert.Contains("online orders wait", Problem(held));
        Assert.True((await OnlineAsync()).MissesGoods);
        await _shop.CheckBooksAsync();

        // It comes back, so the online order has it again.
        Assert.Equal(HttpStatusCode.Created, (await _shop.ReturnPartAsync(await _shop.GetOrderAsync(held.Id), 1)).Status);
        Assert.False((await OnlineAsync()).MissesGoods);
        await _shop.CheckBooksAsync();
    }

    /// <summary>A till cannot stop anybody from giving more than the role allows, so somebody has to see it.</summary>
    [Fact]
    public async Task What_the_role_does_not_allow_is_shown()
    {
        var book = await _shop.AddBookAsync(stock: 9);
        var clerk = await _shop.AddStaffAsync([Permission.Sell], maxDiscountPercent: 5);
        var half = Sale([Line(book, 1)], 40_000) with { Discount = new Discount(50, null) };
        Assert.Equal(HttpStatusCode.NoContent, (await clerk.Client.SendAsync(HttpMethod.Post, "/api/offline-sales", half)).Status);
        Assert.Contains("more than 5% off", Problem(await FindAsync(half.Id)));
        Assert.Contains("more than 5% off", Problem(await SyncOkAsync(Sale([Line(book, 1)], 40_000) with { Discount = new Discount(50, null), SoldBy = clerk.Account.Id })));
        Assert.Empty((await SyncOkAsync(Sale([Line(book, 1)], 40_000) with { Discount = new Discount(50, null) })).Problems);

        await _shop.SetAsync("discount-reason-required", true);
        Assert.Contains("why there is a discount", Problem(await SyncOkAsync(Sale([Line(book, 1)], 40_000) with { Discount = new Discount(50, null) })));
        Assert.Empty((await SyncOkAsync(Sale([Line(book, 1)], 40_000) with { Discount = new Discount(50, null), DiscountReason = "Torn" })).Problems);
        Assert.Contains("the tax", Problem(await SyncOkAsync(Sale([Line(book, 1)], 80_000) with { PricesIncludeTax = false })));
    }

    /// <summary>The goods left the shelf before the count, and the books heard of it after.</summary>
    [Fact]
    public async Task Goods_that_were_counted_in_between_are_shown()
    {
        var book = await _shop.AddBookAsync(stock: 5);
        var sale = Sale([Line(book, 2)], 160_000);
        _shop.Factory.Clock.Skip(TimeSpan.FromMinutes(10));
        var count = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.OK, (await _shop.PostAsync("/api/stock-counts", new { id = count, locationId = _shop.LocationId, variantIds = new[] { book } })).Status);
        await _shop.Owner.SendAsync(HttpMethod.Put, $"/api/stock-counts/{count}/lines", new { lines = new[] { new { variantId = book, counted = 3 } } });
        var posted = await _shop.PostAsync($"/api/stock-counts/{count}/post", new { });
        Assert.True((int)posted.Status < 300, posted.Body);
        Assert.Contains("counted after this sale", Problem(await SyncOkAsync(sale)));
    }

    /// <summary>Otherwise somebody invents a sale and takes its money out of the drawer.</summary>
    [Fact]
    public async Task Nobody_gets_cash_for_a_sale_that_somebody_has_to_look_at()
    {
        var book = await _shop.AddBookAsync(stock: 5);
        var clerk = await _shop.AddStaffAsync([Permission.Sell, Permission.TakeReturns, Permission.ViewOrders]);
        var invented = await SyncOkAsync(Sale([Line(book, 1)], 80_000) with { CashShiftId = Guid.NewGuid() });
        Assert.Contains("No cash shift was open for this sale", Problem(invented));
        var order = await _shop.GetOrderAsync(invented.Id);
        Task<Reply> ReturnAsync() => clerk.Client.SendAsync(HttpMethod.Post, "/api/returns", new
        {
            id = Guid.NewGuid(), orderId = order.Id, lines = new[] { new { orderLineId = order.Lines[0].Id, quantity = 1, condition = "Resellable" } },
        });
        await _shop.PostAsync("/api/cash-movements", new { id = Guid.NewGuid(), cashShiftId = _shop.ShiftId, kind = "Added", amount = 500_000, reason = "Change" });
        Assert.Equal("offline_sale_open", (await ReturnAsync()).ErrorCode);
        await ReviewAsync(invented.Id, isReal: true);
        Assert.Equal(HttpStatusCode.Created, (await ReturnAsync()).Status);
        Assert.Equal(("Front desk", ShopFactory.OwnerEmail), (order.Offline!.Till, order.Offline.SoldBy.Name));
    }

    [Fact]
    public async Task A_customer_who_paid_too_little_gets_back_what_they_paid()
    {
        var book = await _shop.AddBookAsync(stock: 5);
        var order = await _shop.GetOrderAsync((await SyncOkAsync(Sale([Line(book, 2)], 100_000))).Id);
        Assert.Equal(HttpStatusCode.Created, (await _shop.ReturnPartAsync(order, 1)).Status);
        Assert.Equal(HttpStatusCode.Created, (await _shop.ReturnPartAsync(order, 1)).Status);
        Assert.Equal([80_000m, 20_000m], (await _shop.GetOrderAsync(order.Id)).Refunds.Select(r => r.Amount));
        await _shop.CheckBooksAsync();
    }

    /// <summary>Rule 7.7: a closed shift never changes. Its cash was counted with this money.</summary>
    /// <summary>An online order still waits for exactly this piece, but it is at another location now.</summary>
    [Fact]
    public async Task A_piece_that_an_order_waits_for_is_not_sold_from_another_location()
    {
        await _shop.OpenWebShopAsync();
        var phone = await _shop.AddPhoneAsync(5_000_000, "A1");
        var waiting = await _shop.PlaceOkAsync(5_000_000, [(phone, 1)]);
        var sale = await SyncOkAsync(Sale([Line(phone, 1, 5_000_000, "A1")], 5_000_000));
        var second = Guid.NewGuid();
        await _shop.PostAsync("/api/locations", new { id = second, name = "Second" });
        await _shop.PostAsync("/api/cash-shifts", new { id = Guid.NewGuid(), locationId = second, openingFloat = 9_000_000 });
        var order = await _shop.GetOrderAsync(sale.Id);
        var back = await _shop.PostAsync("/api/returns", new
        {
            id = Guid.NewGuid(), orderId = sale.Id, locationId = second, lines = new[] { new { orderLineId = order.Lines[0].Id, quantity = 1, condition = "Resellable" } },
        });
        Assert.True(back.Status == HttpStatusCode.Created, back.Body);
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync($"/api/locations/{second}/sell-online", new { })).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await _shop.PlaceAsync(WebShopClient.NewOrder(5_000_000, [(phone, 1)]))).Status);
        await _shop.CheckBooksAsync();

        // It goes back to where the order waits, and the order can go on.
        var transfer = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.Created, (await _shop.PostAsync("/api/stock-transfers", new { id = transfer, fromId = second, toId = _shop.LocationId, lines = new[] { new { variantId = phone, serial = "A1" } } })).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync($"/api/stock-transfers/{transfer}/receive", new { })).Status);
        await _shop.CheckBooksAsync();
        await _shop.SendAsync(waiting);
        await _shop.CheckBooksAsync();
    }

    /// <summary>Rule 8.4: whoever sells sees the money on the bank account, so this works without a connection to the server.</summary>
    [Fact]
    public async Task A_transfer_without_a_connection_is_kept_apart_from_the_cash()
    {
        await _shop.OpenWebShopAsync();
        var book = await _shop.AddBookAsync(stock: 5);
        var both = await SyncOkAsync(Sale([Line(book, 1)], 80_000) with { Transfer = new { amount = 30_000, reference = "POSABC" } });
        Assert.Empty(both.Problems);
        Assert.Equal([("BankTransfer", 30_000m), ("Cash", 50_000m)], (await _shop.GetOrderAsync(both.Id)).Payments.Select(p => (p.Method, p.Amount)).Order());

        // Without cash, it does not matter whether a shift was open.
        Assert.Empty((await SyncOkAsync(Sale([Line(book, 1)], 80_000) with { CashShiftId = Guid.NewGuid(), Transfer = new { amount = 80_000 } })).Problems);
        var shift = await _shop.GetShiftAsync();
        Assert.Equal((50_000m, 30_000m), (shift.Cash.Sales, shift.Transfers));

        var tooMuch = Sale([Line(book, 1)], 80_000) with { Transfer = new { amount = 80_001 } };
        Assert.Equal(HttpStatusCode.NoContent, (await SyncAsync(tooMuch)).Status);
        Assert.Equal("Waiting", (await FindAsync(tooMuch.Id)).Status);

        var cashier = await _shop.AddStaffAsync([Permission.Sell]);
        var odd = Sale([Line(book, 1)], 80_000) with { SoldBy = cashier.Account.Id, Transfer = new { amount = 80_000 } };
        Assert.Contains("may not take bank transfers. Check that 80000 arrived", Problem(await SyncOkAsync(odd)));
        Assert.Null((await cashier.Client.SendAsync(HttpMethod.Get, $"/api/offline-tills/{_till}/price-list")).Read<TillState>().PriceList!.TransferAccount);
        Assert.Equal("970403", (await _shop.GetAsync<TillState>($"/api/offline-tills/{_till}/price-list")).PriceList!.TransferAccount!.BankCode);
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task Money_that_arrives_after_the_shift_was_closed_does_not_change_the_shift()
    {
        var book = await _shop.AddBookAsync(stock: 1);
        var body = Sale([Line(book, 1)], 80_000);
        _shop.Factory.Clock.Skip(TimeSpan.FromMinutes(1));
        await _shop.PostAsync($"/api/cash-shifts/{_shop.ShiftId}/close", new { countedCash = 80_000, note = "Too much" });
        var before = await _shop.GetShiftAsync();
        await _shop.OpenShiftAsync("Main", 0);
        var sale = await SyncOkAsync(body);
        Assert.Contains("The cash shift was closed before this sale arrived, so its difference contains 80000", Problem(sale));
        Assert.Equal((before.Cash.Expected, before.Difference), ((await _shop.GetShiftAsync()).Cash.Expected, (await _shop.GetShiftAsync()).Difference));
        Assert.Equal("Paid", (await _shop.GetOrderAsync(sale.Id)).PaymentStatus);
        await _shop.CheckBooksAsync();
    }

    /// <summary>Rule 8.5.</summary>
    [Fact]
    public async Task What_a_blocked_till_sends_waits_for_a_person()
    {
        var book = await _shop.AddBookAsync(stock: 5);
        await _shop.PostAsync($"/api/offline-tills/{_till}/block", new { });
        Assert.Null((await PriceListAsync()).PriceList);
        Assert.Equal("till_blocked", (await _shop.PostAsync($"/api/offline-tills/{_till}/allow", new { })).ErrorCode);
        var (real, fake) = (Sale([Line(book, 1)], 80_000), Sale([Line(book, 4)], 4));
        await SyncAsync(real);
        await SyncAsync(fake);
        Assert.Equal(5, await _shop.OnHandAsync(book));
        Assert.Equal(HttpStatusCode.NotFound, (await _shop.Owner.SendAsync(HttpMethod.Get, $"/api/orders/{real.Id}")).Status);
        Assert.All(await SalesAsync(open: true), s => Assert.Equal(("Waiting", "The till is blocked.", "Dune"), (s.Status, s.Problems.Single(), s.Lines[0].Name)));

        var staff = await _shop.AddStaffAsync([Permission.Sell]);
        Assert.Equal(HttpStatusCode.Forbidden, (await staff.Client.SendAsync(HttpMethod.Post, $"/api/offline-sales/{real.Id}/review", new { isReal = true })).Status);
        var elsewhere = await _shop.AddStaffAsync([Permission.ReviewOfflineSales], locationId: await _shop.AddLocationAsync());
        Assert.Equal("[]", (await elsewhere.Client.SendAsync(HttpMethod.Get, "/api/offline-sales")).Body);
        Assert.Equal(HttpStatusCode.NotFound, (await elsewhere.Client.SendAsync(HttpMethod.Post, $"/api/offline-sales/{real.Id}/review", new { isReal = true })).Status);

        Assert.Contains("\"note\"", (await ReviewAsync(fake.Id, isReal: false)).Body);
        Assert.Equal(HttpStatusCode.NoContent, (await ReviewAsync(fake.Id, isReal: false, "The thief made it up")).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await ReviewAsync(real.Id, isReal: true)).Status);
        Assert.Equal("already_reviewed", (await ReviewAsync(real.Id, isReal: true)).ErrorCode);

        // What is found while recording it is shown as well, before the sale leaves the list.
        var odd = Sale([Line(book, 1, 100)], 7);
        await SyncAsync(odd);
        Assert.Equal(HttpStatusCode.NoContent, (await ReviewAsync(odd.Id, isReal: true)).Status);
        var recorded = Assert.Single(await SalesAsync(open: true));
        Assert.Equal((true, 2), (recorded.IsInTheBooks, recorded.Problems.Count));
        Assert.Equal(HttpStatusCode.NoContent, (await ReviewAsync(odd.Id, isReal: true)).Status);
        Assert.Empty(await SalesAsync(open: true));
        Assert.Equal((3, 2), (await _shop.OnHandAsync(book), await _shop.CountAsync("orders")));
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task Only_the_owner_allows_a_till_and_a_price_list_has_no_secrets()
    {
        await _shop.AddBookAsync(stock: 5, unitCost: 51_234);
        await _shop.AddPhoneAsync(5_000_000, "S1");
        var staff = await _shop.AddStaffAsync([Permission.Sell], maxDiscountPercent: 5);
        var id = Guid.NewGuid();
        Task<Reply> AskAsync() => staff.Client.SendAsync(HttpMethod.Post, "/api/offline-tills", new { id, locationId = _shop.LocationId, name = "Mine" });
        Assert.Equal(HttpStatusCode.NoContent, (await AskAsync()).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await AskAsync()).Status);
        foreach (var path in new[] { $"/api/offline-tills/{id}/allow", $"/api/offline-tills/{id}/block" })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await staff.Client.SendAsync(HttpMethod.Post, path)).Status);
        }

        Assert.Equal(HttpStatusCode.Forbidden, (await staff.Client.SendAsync(HttpMethod.Get, "/api/offline-tills")).Status);
        Assert.Contains("\"Waiting\"", (await staff.Client.SendAsync(HttpMethod.Get, $"/api/offline-tills/{id}/price-list")).Body);
        _shop.Factory.Clock.Skip(Confirmation.Lifetime);
        Assert.Equal("confirmation_needed", (await _shop.PostAsync($"/api/offline-tills/{id}/allow", new { })).ErrorCode);
        await _shop.Owner.ConfirmAsync();
        await _shop.PostAsync($"/api/offline-tills/{id}/allow", new { });
        Assert.Equal(["T2-", "T1-"], (await _shop.GetAsync<List<TillResponse>>("/api/offline-tills")).Select(t => t.Prefix));

        await _shop.SetAsync("return-days", 7);
        var body = await staff.Client.SendAsync(HttpMethod.Get, $"/api/offline-tills/{id}/price-list");
        Assert.DoesNotContain("51234", body.Body);
        var list = body.Read<TillState>().PriceList!;
        // The receipt of the till says the same day as the order will.
        Assert.InRange(list.ReturnEnds.Count, 2, 3);
        Assert.All(list.ReturnEnds, end => Assert.Equal(Shop.EndAfter(end.SoldBefore.AddSeconds(-1), 7), end.Until));
        Assert.Equal((2, "S1", 5m, 24), (list.Items.Count, list.Pieces.Single().Serial, list.MaxDiscountPercent, (int)(list.GoodUntil - list.At).TotalHours));

        var elsewhere = await _shop.AddStaffAsync([Permission.Sell], locationId: await _shop.AddLocationAsync());
        Assert.Equal(HttpStatusCode.Forbidden, (await elsewhere.Client.SendAsync(HttpMethod.Get, $"/api/offline-tills/{id}/price-list")).Status);
    }

    [Fact]
    public async Task Nonsense_is_refused_and_a_sale_that_cannot_be_an_order_waits()
    {
        var book = await _shop.AddBookAsync(stock: 5);
        var sale = Sale([Line(book, 1)], 80_000);
        foreach (var (wrong, field) in new (SaleBody, string)[]
        {
            (sale with { Lines = [] }, "lines"), (sale with { Number = " " }, "number"), (sale with { Total = -1 }, "total"),
        })
        {
            Assert.Contains($"\"{field}\"", (await SyncAsync(wrong)).Body);
        }

        // The goods are gone, so a sale that the till should not have made is kept, and a person decides.
        foreach (var odd in new[]
        {
            Sale([Line(book, 0)], 0), Sale([Line(book, 1.5m)], 120_000), Sale([Line(book, 1, -1)], 0), Sale([Line(book, 1, serial: "S1"), Line(book, 1, serial: "s1")], 160_000),
            Sale([Line(book, 1)], 80_000.5m), Sale([new { variantId = book }], 80_000), Sale([Line(book, 1)], 70_000) with { Discount = new Discount(12.345m, null) },
        })
        {
            Assert.Equal(HttpStatusCode.NoContent, (await SyncAsync(odd)).Status);
            Assert.Equal("Waiting", (await FindAsync(odd.Id)).Status);
            Assert.Equal(HttpStatusCode.BadRequest, (await ReviewAsync(odd.Id, isReal: true)).Status);
            Assert.Equal(HttpStatusCode.NoContent, (await ReviewAsync(odd.Id, isReal: false, "Entered again by hand")).Status);
        }

        var longNumber = await SyncOkAsync(sale with { Id = Guid.NewGuid(), Number = "T1-" + new string('1', 60) });
        Assert.Contains("belongs to another sale", Problem(longNumber));
        Assert.Contains("The clock of the till is wrong", Problem(await SyncOkAsync(Sale([Line(book, 1)], 80_000) with { PricesFrom = DateTimeOffset.MaxValue })));
        var old = await SyncOkAsync(Sale([Line(book, 1)], 80_000) with { SoldAt = Now().AddYears(-6) });
        Assert.Contains("The clock of the till is wrong", Problem(old));
        Assert.True((await _shop.GetOrderAsync(old.Id)).CreatedAt > Now().AddMinutes(-5));

        Assert.Equal(HttpStatusCode.NotFound, (await SyncAsync(sale with { TillId = Guid.NewGuid() })).Status);
        var unknown = Sale([Line(Guid.NewGuid(), 1)], 80_000);
        Assert.Equal(HttpStatusCode.NoContent, (await SyncAsync(unknown)).Status);
        Assert.Equal(("Waiting", "Unknown product"), ((await FindAsync(unknown.Id)).Status, (await FindAsync(unknown.Id)).Lines[0].Name));
        Assert.Equal(3, await _shop.CountAsync("orders"));
        await _shop.CheckBooksAsync();
    }

    /// <summary>The same file is a test of the till. So both always agree, to the last unit.</summary>
    [Fact]
    public void The_server_calculates_what_a_till_calculates()
    {
        var cases = JsonSerializer.Deserialize<List<PriceCase>>(File.ReadAllText(Path.Combine(Shop.RepositoryFolder, "tests", "offline-prices.json")), ShopFactory.Json)!;
        Assert.True(cases.Count > 100);
        Assert.All(cases, c =>
        {
            var lines = SalePricing.Price(
                [.. c.Lines.Select(l => new PricedItem(Guid.Empty, "", "", "", null, null, l.Quantity, l.UnitPrice, 0, l.TaxRate, l.Discount))], c.Discount,
                new PricingRules(c.PricesIncludeTax, 100), Currency.FromCode(c.Currency)).Value;
            Assert.Equal(c.LineTotals, lines.Select(l => l.LineTotal));
            Assert.Equal((c.Total, c.Tax), (lines.Sum(l => l.LineTotal), lines.Sum(l => l.TaxAmount)));
        });
    }

    private sealed record PriceCase(string Currency, bool PricesIncludeTax, List<PriceCaseLine> Lines, Discount? Discount, decimal Total, decimal Tax, List<decimal> LineTotals);

    private sealed record PriceCaseLine(decimal UnitPrice, decimal Quantity, decimal TaxRate, Discount? Discount);

    private sealed record SaleBody(
        Guid Id, Guid TillId, string Number, DateTimeOffset SoldAt, Guid SoldBy, DateTimeOffset PricesFrom, bool PricesIncludeTax, object[] Lines, decimal Total,
        Guid CashShiftId, Discount? Discount = null, string? DiscountReason = null, object? Transfer = null);

    private DateTimeOffset Now() => _shop.Factory.Clock.GetUtcNow();

    private SaleBody Sale(object[] lines, decimal total, DateTimeOffset? soldAt = null) => new(
        Guid.NewGuid(), _till, $"T1-{++_number:D6}", soldAt ?? Now(), _owner, (soldAt ?? Now()).AddMinutes(-5), true, lines, total, _shop.ShiftId);

    private static object Line(Guid variantId, decimal quantity, decimal unitPrice = 80_000, string? serial = null) =>
        serial is null ? new { variantId, quantity, unitPrice, taxRate = 0 } : new { variantId, serial, unitPrice, taxRate = 0 };

    private Task<Reply> SyncAsync(SaleBody sale) => _shop.PostAsync("/api/offline-sales", sale);

    private async Task<OfflineSaleResponse> SyncOkAsync(SaleBody sale)
    {
        var reply = await SyncAsync(sale);
        Assert.True(reply.Status == HttpStatusCode.NoContent, reply.Body);
        return await FindAsync(sale.Id);
    }

    private async Task<OfflineSaleResponse> FindAsync(Guid id) => (await SalesAsync(open: false)).Single(s => s.Id == id);

    private static string Problem(OfflineSaleResponse sale)
    {
        Assert.True(sale is { IsInTheBooks: true, NeedsReview: true }, sale.ToString());
        return Assert.Single(sale.Problems);
    }

    private Task<List<OfflineSaleResponse>> SalesAsync(bool open) => _shop.GetAsync<List<OfflineSaleResponse>>($"/api/offline-sales?open={open}");

    private Task<Reply> ReviewAsync(Guid id, bool isReal, string? note = null) => _shop.PostAsync($"/api/offline-sales/{id}/review", new { isReal, note });

    private async Task<TillState> PriceListAsync() => await _shop.GetAsync<TillState>($"/api/offline-tills/{_till}/price-list");

    private async Task<OnlineOrderSummary> OnlineAsync() => Assert.Single(await _shop.GetAsync<List<OnlineOrderSummary>>("/api/online-orders?open=true"));
}
