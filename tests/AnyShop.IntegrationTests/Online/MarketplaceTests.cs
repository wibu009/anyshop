using AnyShop.Modules.Orders.Application.Online.GetDeliveryCash;
using System.Net;
using System.Text.Json;
using System.Web;
using AnyShop.CarrierSimulator;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Outbox;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Catalog.Application.Products;
using AnyShop.Modules.Orders.Application.Marketplaces;
using AnyShop.Modules.Orders.Application.Orders.GetOrder;
using AnyShop.Modules.Inventory.Application.Stock.GetStockLevels;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.IntegrationTests.Online;

/// <summary>Shops at Shopee and TikTok Shop share the stock with this one (rule 5.27).</summary>
public sealed class MarketplaceTests : IAsyncLifetime
{
    private readonly Guid _shopee = Guid.NewGuid();
    private readonly Guid _tikTok = Guid.NewGuid();
    private CarrierServer _server = null!;
    private Shop _shop = null!;
    private Guid _book;
    private string _sku = null!;

    private SimulatedMarket Shopee => _server.Markets.Shopee;
    private SimulatedMarket TikTok => _server.Markets.TikTok;

    public async ValueTask InitializeAsync()
    {
        _server = await CarrierServer.StartAsync();
        _shop = await Shop.StartAsync(_server.Settings);
        (Shopee.Now, TikTok.Now) = (_shop.Factory.Clock.GetUtcNow, _shop.Factory.Clock.GetUtcNow);
        _book = await _shop.AddBookAsync(price: 100_000, stock: 10);
        _sku = (await _shop.GetAsync<List<ProductResponse>>("/api/products")).Single().Variants.Single().Sku;
        await _shop.OpenWebShopAsync(withBankAccount: false);
        await _shop.Database.ExecuteAsync("UPDATE products SET is_online = true");
    }

    public async ValueTask DisposeAsync()
    {
        await _shop.DisposeAsync();
        await _server.DisposeAsync();
    }

    [Theory]
    [InlineData("shopee")]
    [InlineData("tiktok-shop")]
    public async Task Both_shops_sell_the_same_pieces(string provider)
    {
        var (market, id) = provider == "shopee" ? (Shopee, _shopee) : (TikTok, _tikTok);
        var listing = market.Offer("Dune", _sku.ToLowerInvariant(), 120_000, isAlone: provider == "shopee");
        await ConnectAsync(provider);
        await SyncAsync(id);
        var connected = await StateAsync();
        Assert.Equal(("Practice shop", false, 1, 0), (connected.Name, connected.NeedsConsent, connected.Listings, connected.Unlinked));
        Assert.Equal(10, listing.Stock);

        // Something sold here is gone there too.
        Assert.Equal(HttpStatusCode.Created, (await _shop.SellAsync(Guid.NewGuid(), 200_000, (_book, 2))).Status);
        await SyncAsync(id);
        Assert.Equal(8, listing.Stock);

        // Something sold there is held here, at the price of the marketplace. A second round changes nothing.
        var bought = market.Buy(new SimulatedLine(listing, 3, 115_000));
        await SyncAsync(id);
        await SyncAsync(id);
        var order = await OrderAsync(bought);
        Assert.Equal((345_000m, 3m, 115_000m, "Confirmed"), (order.Total, order.Lines.Single().Quantity, order.Lines.Single().UnitPrice, order.Status));
        Assert.Equal((provider == "shopee" ? "Shopee" : "TikTokShop", true, bought.Number), (order.Online!.Source, order.Online.Marketplace!.IsFollowed, order.Online.Marketplace.Number));
        Assert.Equal((8m, 5m), await StockAsync());
        Assert.Equal(5, listing.Stock);
        // People decide about it there, and not here.
        Assert.Equal("of_marketplace", (await _shop.PostAsync($"/api/online-orders/{order.Id}/cancel", new { reason = "No" })).ErrorCode);
        Assert.Equal("of_marketplace", (await _shop.PostAsync("/api/shipments", new { id = Guid.NewGuid(), orderId = order.Id, carrier = "Fast Post" })).ErrorCode);

        // The carrier has it, the customer keeps it, and the marketplace owes the money.
        market.Move(bought, market.Stages[1]);
        await SyncAsync(id);
        Assert.Equal((5m, 5m), await StockAsync());
        var shipment = Assert.Single((await _shop.GetOrderAsync(order.Id)).Online!.Shipments);
        Assert.Equal((345_000m, "OnTheWay"), (shipment.ToCollect, shipment.Status));
        market.Move(bought, "COMPLETED");
        await SyncAsync(id);
        order = await _shop.GetOrderAsync(order.Id);
        Assert.Equal(("Completed", "Paid", 0m), (order.Status, order.PaymentStatus, order.Online!.Due));
        var owed = (await _shop.GetAsync<JsonElement>("/api/delivery-cash")).GetRawText();
        Assert.Contains("345000", owed);
        Assert.Contains(provider == "shopee" ? "Shopee" : "TikTok Shop", owed);
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task An_order_is_cancelled_or_comes_back()
    {
        var listing = Shopee.Offer("Dune", _sku, 120_000);
        await ConnectAsync("shopee");
        await SyncAsync(_shopee);
        var (early, late, unknown) = (Shopee.Buy(new SimulatedLine(listing, 1, 120_000)), Shopee.Buy(new SimulatedLine(listing, 2, 120_000)), Shopee.Buy(new SimulatedLine(listing, 1, 120_000)));
        // Nobody here ever heard of this one before it was over.
        Shopee.Move(unknown, "CANCELLED", "Changed their mind");
        await SyncAsync(_shopee);
        Assert.Equal((10m, 7m), await StockAsync());
        Assert.Equal(2, await _shop.Database.QueryAsync<long>("SELECT count(*) FROM orders"));

        Shopee.Move(early, "CANCELLED", "Changed their mind");
        Shopee.Move(late, "SHIPPED");
        await SyncAsync(_shopee);
        var cancelled = await OrderAsync(early);
        Assert.Equal("Cancelled", cancelled.Status);
        Assert.Contains("Changed their mind", cancelled.Online!.CancelReason);
        Assert.Equal((8m, 8m), await StockAsync());

        // On the way back, the goods are nobody's stock until somebody has looked at them.
        Shopee.Move(late, "TO_RETURN", "Broken");
        await SyncAsync(_shopee);
        await SyncAsync(_shopee);
        var order = await OrderAsync(late);
        Assert.Equal("Failed", Assert.Single(order.Online!.Shipments).Status);
        Assert.Equal((8m, 8m), await StockAsync());
        Assert.Equal(late.Number, Assert.Single((await StateAsync()).ToHelp).Number);
        var back = await _shop.PostAsync($"/api/shipments/{order.Online.Shipments[0].Id}/came-back", new { id = Guid.NewGuid(), lines = order.Lines.Select(l => new { orderLineId = l.Id, l.Quantity, condition = "Resellable" }) });
        Assert.True(back.Status < HttpStatusCode.BadRequest, back.Body);
        Assert.Equal((10m, 10m), await StockAsync());
        Assert.Empty((await StateAsync()).ToHelp);
        Shopee.Move(late, "CANCELLED");
        await SyncAsync(_shopee);
        Assert.Equal(0, await _shop.Database.QueryAsync<long>("SELECT count(*) FROM marketplace_orders WHERE status <> 'Closed'"));
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task What_does_not_fit_waits_for_a_person()
    {
        var strange = Shopee.Offer("Something else", "NOT-HERE", 50_000);
        await ConnectAsync("shopee");
        await SyncAsync(_shopee);
        Assert.Equal(1, (await StateAsync()).Unlinked);
        var bought = Shopee.Buy(new SimulatedLine(strange, 12, 50_000));
        await SyncAsync(_shopee);
        await SyncAsync(_shopee);
        var help = Assert.Single((await StateAsync()).ToHelp);
        Assert.Equal((bought.Number, null), (help.Number, help.OrderId));
        Assert.Contains("Something else", help.Problem);

        // Somebody says what it is, and now the stock is too small.
        var cashier = (await _shop.AddStaffAsync([Permission.Sell])).Client;
        var found = Assert.Single(await _shop.GetAsync<List<ListingResponse>>($"/api/marketplaces/{_shopee}/listings?show=unlinked&search=else"));
        Assert.Equal(HttpStatusCode.Forbidden, (await cashier.SendAsync(HttpMethod.Put, $"/api/marketplaces/{_shopee}/listings/{found.Id}", new { variantId = _book })).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.Owner.SendAsync(HttpMethod.Put, $"/api/marketplaces/{_shopee}/listings/{found.Id}", new { variantId = _book })).Status);
        await SyncAsync(_shopee);
        Assert.Contains("10", Assert.Single((await StateAsync()).ToHelp).Problem);
        Assert.Equal(0, await _shop.Database.QueryAsync<long>("SELECT count(*) FROM orders"));

        // The goods arrive, and the order is there by itself. The SKU does not change what a person said.
        Assert.Equal(HttpStatusCode.Created, (await _shop.ReceiveAsync(_book, 5, 40_000)).Status);
        await SyncAsync(_shopee);
        Assert.Empty((await StateAsync()).ToHelp);
        Assert.Equal((15m, 3m), await StockAsync());
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync($"/api/marketplaces/{_shopee}/read-again", new { })).Status);
        await SyncAsync(_shopee);
        Assert.Equal(3, strange.Stock);

        // Some pieces are kept back, and never less than nothing is offered.
        Assert.Equal(HttpStatusCode.BadRequest, (await _shop.Owner.SendAsync(HttpMethod.Put, $"/api/marketplaces/{_shopee}/keep-back", new { keepBack = -1 })).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.Owner.SendAsync(HttpMethod.Put, $"/api/marketplaces/{_shopee}/keep-back", new { keepBack = 5 })).Status);
        await SyncAsync(_shopee);
        Assert.Equal(0, strange.Stock);

        // What was bought before both shops knew each other was handled by hand.
        var old = Shopee.Buy(new SimulatedLine(strange, 1, 50_000));
        await _shop.Database.ExecuteAsync("UPDATE marketplace_shops SET orders_since = now() + interval '1 day'");
        await SyncAsync(_shopee);
        Assert.Equal(1, await _shop.Database.QueryAsync<long>("SELECT count(*) FROM orders"));
        Assert.DoesNotContain((await StateAsync()).ToHelp, o => o.Number == old.Number);
    }

    [Fact]
    public async Task Tokens_are_renewed_and_an_end_of_the_consent_is_said()
    {
        TikTok.Offer("Dune", _sku, 120_000, isAlone: false);
        await ConnectAsync("tiktok-shop");
        await SyncAsync(_tikTok);
        var first = TikTok.Access;
        await SyncAsync(_tikTok);
        Assert.Equal(first, TikTok.Access);
        _shop.Factory.Clock.Skip(TimeSpan.FromHours(4));
        await SyncAsync(_tikTok);
        Assert.NotEqual(first, TikTok.Access);

        // It ends before its time, and the next round gets a new one.
        _shop.Factory.Clock.Skip(TimeSpan.FromMinutes(31));
        TikTok.ForgetToken();
        await SyncAsync(_tikTok);
        await SyncAsync(_tikTok);
        Assert.Equal((false, null), ((await StateAsync()).NeedsConsent, (await StateAsync()).Problem));

        // Without an answer, nothing is decided. With a clear no, the owner has to agree again.
        TikTok.IsAway = true;
        await SyncAsync(_tikTok);
        var state = await StateAsync();
        Assert.False(state.NeedsConsent);
        Assert.NotNull(state.Problem);
        (TikTok.IsAway, TikTok.HasNoConsent) = (false, true);
        _shop.Factory.Clock.Skip(TimeSpan.FromMinutes(31));
        TikTok.ForgetToken();
        await SyncAsync(_tikTok);
        await SyncAsync(_tikTok);
        Assert.True((await StateAsync()).NeedsConsent);
        var asked = TikTok.Requests.Count;
        await SyncAsync(_tikTok);
        Assert.Equal(asked, TikTok.Requests.Count);

        TikTok.HasNoConsent = false;
        await _shop.Owner.ConfirmAsync();
        var page = await _shop.PostAsync($"/api/marketplaces/{_tikTok}/consent", new { });
        Assert.Contains($"state={_tikTok}", page.Read<string>());
        Assert.Equal("marketplace_refused", (await _shop.PostAsync($"/api/marketplaces/{_tikTok}/open", new { code = "wrong" })).ErrorCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync($"/api/marketplaces/{_tikTok}/open", new { code = TikTok.Code })).Status);
        await SyncAsync(_tikTok);
        Assert.Equal((false, null), ((await StateAsync()).NeedsConsent, (await StateAsync()).Problem));

        // One product that the marketplace refuses does not stop the others.
        var (locked, free) = (TikTok.Offer("Locked", null, 1, isAlone: false), TikTok.Listings.Values.Single(l => l.Title == "Dune"));
        TikTok.RefusedModel = locked.ModelId;
        await _shop.PostAsync($"/api/marketplaces/{_tikTok}/read-again", new { });
        await SyncAsync(_tikTok);
        var found = Assert.Single(await _shop.GetAsync<List<ListingResponse>>($"/api/marketplaces/{_tikTok}/listings?show=unlinked"));
        await _shop.Owner.SendAsync(HttpMethod.Put, $"/api/marketplaces/{_tikTok}/listings/{found.Id}", new { variantId = _book });
        await _shop.SellAsync(Guid.NewGuid(), 100_000, (_book, 1));
        await SyncAsync(_tikTok);
        Assert.Equal((9, 0, 1), (free.Stock, locked.Stock, (await StateAsync()).Refused));
    }

    [Fact]
    public async Task Only_the_owner_connects_and_nobody_sees_a_key()
    {
        var id = Guid.NewGuid();
        object Ask(string appId = SimulatedMarket.AppId, string environment = "Practice") => new { id, provider = "shopee", environment, appId, appSecret = Shopee.AppSecret };
        Assert.Equal("confirmation_needed", (await _shop.PostAsync("/api/marketplaces", Ask())).ErrorCode);
        await _shop.Owner.ConfirmAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await _shop.PostAsync("/api/marketplaces", Ask("12\n3"))).Status);
        Assert.Equal(HttpStatusCode.OK, (await _shop.PostAsync("/api/marketplaces", Ask())).Status);
        var manager = (await _shop.AddStaffAsync([Permission.ManageProducts, Permission.ManageOnlineOrders])).Client;
        Assert.Equal(HttpStatusCode.Forbidden, (await manager.SendAsync(HttpMethod.Post, $"/api/marketplaces/{id}/open", new { code = Shopee.Code, shopNumber = "220011" })).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await manager.SendAsync(HttpMethod.Post, $"/api/marketplaces/{id}/remove", new { })).Status);
        var seen = (await manager.SendAsync(HttpMethod.Get, "/api/marketplaces")).Body;
        Assert.DoesNotContain(Shopee.AppSecret, seen);
        Assert.Equal(0, await _shop.Database.QueryAsync<long>($"SELECT count(*) FROM marketplace_shops WHERE app_secret LIKE '%{Shopee.AppSecret}%'"));

        // A page that was never finished is not in the way of the next try, and a connected shop is.
        await ConnectAsync("shopee");
        Assert.Equal("marketplace_connected", (await _shop.PostAsync("/api/marketplaces", Ask())).ErrorCode);
        Assert.DoesNotContain(Shopee.Access, await _shop.Database.QueryAsync<string>("SELECT string_agg(coalesce(tokens, ''), ' ') FROM marketplace_shops"));

        // Without the marketplace, its orders are orders like all others.
        var listing = Shopee.Offer("Dune", _sku, 120_000);
        await SyncAsync(_shopee);
        var order = await _shop.GetOrderAsync((await BuyAndReadAsync(listing)).Id);
        await _shop.Owner.ConfirmAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync($"/api/marketplaces/{_shopee}/remove", new { })).Status);
        Assert.Null(await HandleAsync(_shopee));
        Assert.Equal(1, await _shop.Database.QueryAsync<long>($"SELECT count(*) FROM marketplace_shops WHERE id = '{_shopee}' AND app_secret = '' AND tokens IS NULL"));
        Assert.Equal(HttpStatusCode.OK, (await _shop.PostAsync($"/api/online-orders/{order.Id}/cancel", new { reason = "The customer called" })).Status);
        await _shop.CheckBooksAsync();
    }

    /// <summary>The counter sells the last pieces while the marketplace has sold them too.</summary>
    [Fact]
    public async Task The_last_piece_is_sold_once()
    {
        var listing = Shopee.Offer("Dune", _sku, 120_000);
        await ConnectAsync("shopee");
        await SyncAsync(_shopee);
        var bought = Shopee.Buy(new SimulatedLine(listing, 10, 120_000));
        var replies = await _shop.Database.OverlapInOrderAsync($"SELECT 1 FROM variants WHERE id = '{_book}' FOR UPDATE",
            async () => (await _shop.SellAsync(Guid.NewGuid(), 1_000_000, (_book, 10))).Status == HttpStatusCode.Created,
            async () => { await SyncAsync(_shopee); return await _shop.Database.QueryAsync<long>("SELECT count(*) FROM marketplace_orders WHERE status = 'Taken'") == 1; });
        // The counter was first, so the order of the marketplace waits for a person.
        Assert.Equal([true, false], replies);
        Assert.Equal(bought.Number, Assert.Single((await StateAsync()).ToHelp).Number);
        Assert.Equal(1, await _shop.Database.QueryAsync<long>("SELECT count(*) FROM orders"));
        await _shop.CheckBooksAsync();
    }

    /// <summary>Shopee gives no price for one piece of a deal, and it can be one that nobody can divide.</summary>
    [Fact]
    public async Task A_deal_costs_what_the_customer_paid()
    {
        var listing = Shopee.Offer("Dune", _sku, 120_000);
        await ConnectAsync("shopee");
        await SyncAsync(_shopee);
        Shopee.ForbiddenPath = "/payment/";
        var bought = Shopee.Buy("Nice\0 to have", new SimulatedLine(listing, 3, 120_000, DealTotal: 100_000));
        await SyncAsync(_shopee);
        Assert.Contains("deal", Assert.Single((await StateAsync()).ToHelp).Problem);
        Shopee.ForbiddenPath = null;
        await SyncAsync(_shopee);
        var order = await OrderAsync(bought);
        Assert.Equal((100_000m, 3m, "Nice to have"), (order.Total, order.Lines.Sum(l => l.Quantity), order.Online!.Contact!.Note));
        Assert.Equal((10m, 7m), await StockAsync());

        // What TikTok itself gives on top still comes to the shop.
        var other = TikTok.Offer("Dune", _sku, 120_000, isAlone: false);
        await ConnectAsync("tiktok-shop");
        await SyncAsync(_tikTok);
        var cheap = TikTok.Buy(new SimulatedLine(other, 1, 110_000, PlatformDiscount: 30_000));
        await SyncAsync(_tikTok);
        Assert.Equal(110_000m, (await OrderAsync(cheap)).Total);
        await _shop.CheckBooksAsync();
    }

    /// <summary>The server was away while the parcel left, so it only hears the end.</summary>
    [Theory]
    [InlineData("shopee")]
    [InlineData("tiktok-shop")]
    public async Task Goods_that_left_unseen_are_not_on_the_shelf(string provider)
    {
        var (market, id) = provider == "shopee" ? (Shopee, _shopee) : (TikTok, _tikTok);
        var listing = market.Offer("Dune", _sku, 120_000, isAlone: provider == "shopee");
        await ConnectAsync(provider);
        await SyncAsync(id);
        var known = market.Buy(new SimulatedLine(listing, 1, 120_000));
        await SyncAsync(id);
        var unknown = market.Buy(new SimulatedLine(listing, 2, 120_000));
        foreach (var order in new[] { known, unknown })
        {
            market.Move(order, market.Stages[1]);
            market.Move(order, market.Stages[^1], "Not at home");
        }

        await SyncAsync(id);
        Assert.Equal((7m, 7m), await StockAsync());
        Assert.Equal("Failed", Assert.Single((await OrderAsync(unknown)).Online!.Shipments).Status);
        Assert.Equal(2, (await StateAsync()).ToHelp.Count);
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task A_part_that_the_customer_takes_back_is_said_and_settled_with_the_marketplace()
    {
        var listing = Shopee.Offer("Dune", _sku, 100_000);
        await ConnectAsync("shopee");
        await SyncAsync(_shopee);
        var (bought, other) = (Shopee.Buy(new SimulatedLine(listing, 3, 100_000)), Shopee.Buy(new SimulatedLine(listing, 1, 100_000)));
        await SyncAsync(_shopee);
        bought.TakenBack = 1;
        Shopee.Move(bought, "PROCESSED");
        await SyncAsync(_shopee);
        var help = Assert.Single((await StateAsync()).ToHelp);
        Assert.Contains("2 of 3", help.Problem);
        Assert.False(help.IsStuck);

        // Somebody read it, and it does not come again.
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync($"/api/marketplaces/{_shopee}/orders/{bought.Number}/dismiss", new { })).Status);
        await SyncAsync(_shopee);
        Assert.Empty((await StateAsync()).ToHelp);
        foreach (var one in new[] { bought, other })
        {
            Shopee.Move(one, "COMPLETED");
        }

        await SyncAsync(_shopee);
        var order = await OrderAsync(bought);
        Assert.Equal((6m, 6m), await StockAsync());

        // The customer got the money there, so nobody here owes it, and the next payout is smaller.
        Assert.True((await _shop.PostAsync("/api/returns/quote", new { orderId = order.Id, lines = new[] { new { orderLineId = order.Lines[0].Id, quantity = 1, condition = "Resellable" } } })).Read<JsonElement>().GetProperty("byMarketplace").GetBoolean());
        var back = await _shop.PostAsync("/api/returns", new { id = Guid.NewGuid(), orderId = order.Id, refundLater = true, lines = new[] { new { orderLineId = order.Lines[0].Id, quantity = 1, condition = "Resellable" } } });
        Assert.True(back.Status == HttpStatusCode.Created, back.Body);
        order = await _shop.GetOrderAsync(order.Id);
        Assert.Equal((0m, "CashOnDelivery", 100_000m), (order.Owed, Assert.Single(order.Refunds).Method, order.Refunds[0].Amount));
        Assert.Equal((7m, 7m), await StockAsync());
        var owed = await _shop.GetAsync<List<OwedDeliveryCash>>("/api/delivery-cash");
        Assert.Equal(300_000m, owed.Sum(o => o.Amount));
        var refund = Assert.Single(owed, o => o.Amount < 0);
        Assert.Equal("paid_back_more", (await _shop.PostAsync("/api/delivery-cash/settle", new { id = Guid.NewGuid(), paymentIds = new[] { refund.PaymentId }, received = 0, note = "Why" })).ErrorCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync("/api/delivery-cash/settle", new { id = Guid.NewGuid(), paymentIds = owed.Select(o => o.PaymentId), received = 270_000, note = "Fee" })).Status);
        Assert.Empty(await _shop.GetAsync<List<OwedDeliveryCash>>("/api/delivery-cash"));
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task What_is_not_sold_here_is_left_out()
    {
        var (book, foreign) = (Shopee.Offer("Dune", _sku, 100_000), Shopee.Offer("Something else", null, 50_000));
        await ConnectAsync("shopee");
        await SyncAsync(_shopee);
        var found = Assert.Single(await _shop.GetAsync<List<ListingResponse>>($"/api/marketplaces/{_shopee}/listings?show=unlinked"));
        await _shop.Owner.SendAsync(HttpMethod.Put, $"/api/marketplaces/{_shopee}/listings/{found.Id}", new { variantId = (Guid?)null });
        Shopee.Buy(new SimulatedLine(foreign, 1, 50_000));
        var mixed = Shopee.Buy(new SimulatedLine(foreign, 1, 50_000), new SimulatedLine(book, 2, 100_000));
        await SyncAsync(_shopee);
        Assert.Equal(200_000m, (await OrderAsync(mixed)).Total);
        Assert.Empty((await StateAsync()).ToHelp);
        Assert.Equal(1, await _shop.CountAsync("marketplace_orders", "status = 'Closed'"));

        // A person can leave an order out that never fits.
        var strange = Shopee.Offer("Another one", null, 50_000);
        var never = Shopee.Buy(new SimulatedLine(strange, 1, 50_000));
        await SyncAsync(_shopee);
        Assert.True(Assert.Single((await StateAsync()).ToHelp).IsStuck);
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync($"/api/marketplaces/{_shopee}/orders/{never.Number}/dismiss", new { })).Status);
        await SyncAsync(_shopee);
        Assert.Empty((await StateAsync()).ToHelp);
        Assert.Equal(1, await _shop.CountAsync("orders"));
    }

    /// <summary>The marketplace says every step once, and the shop may not be ready for it then.</summary>
    [Fact]
    public async Task A_step_that_does_not_work_is_tried_until_it_does()
    {
        var listing = Shopee.Offer("Dune", _sku, 100_000);
        await ConnectAsync("shopee");
        await SyncAsync(_shopee);
        var bought = Shopee.Buy(new SimulatedLine(listing, 2, 100_000));
        await SyncAsync(_shopee);
        var broken = await _shop.PostAsync("/api/stock-write-offs", new { id = Guid.NewGuid(), _shop.LocationId, reason = "Damaged", lines = new[] { new { variantId = _book, quantity = 9 } } });
        Assert.True(broken.Status < HttpStatusCode.BadRequest, broken.Body);
        Shopee.Move(bought, "SHIPPED");
        await SyncAsync(_shopee);
        var help = Assert.Single((await StateAsync()).ToHelp);
        Assert.True(help.IsStuck);
        Assert.Equal("still_tried", (await _shop.PostAsync($"/api/marketplaces/{_shopee}/orders/{bought.Number}/dismiss", new { })).ErrorCode);

        // Long after the marketplace said it.
        _shop.Factory.Clock.Skip(TimeSpan.FromHours(1));
        await SyncAsync(_shopee);
        await _shop.ReceiveAsync(_book, 5, 40_000);
        await SyncAsync(_shopee);
        Assert.Empty((await StateAsync()).ToHelp);
        Assert.Equal((4m, 4m), await StockAsync());
        Assert.Equal("OnTheWay", Assert.Single((await OrderAsync(bought)).Online!.Shipments).Status);
        await _shop.CheckBooksAsync();
    }

    /// <summary>One bad answer must not stop everything else, and nobody asks for new tokens again and again.</summary>
    [Theory]
    [InlineData("shopee")]
    [InlineData("tiktok-shop")]
    public async Task A_missing_right_is_said_and_the_rest_goes_on(string provider)
    {
        var (market, id) = provider == "shopee" ? (Shopee, _shopee) : (TikTok, _tikTok);
        var listing = market.Offer("Dune", _sku, 120_000, isAlone: provider == "shopee");
        market.ForbiddenPath = "/product/";
        await ConnectAsync(provider);
        await SyncAsync(id);
        var bought = market.Buy(new SimulatedLine(listing, 1, 120_000));
        Assert.True(await HandleAsync(id) >= TimeSpan.FromMinutes(5));
        var tokens = market.Access;
        await SyncAsync(id);
        Assert.Equal(tokens, market.Access);
        var state = await StateAsync();
        Assert.Equal((false, true), (state.NeedsConsent, state.Problem is not null && state.LastContactAt is not null));
        Assert.Equal(120_000m, (await OrderAsync(bought)).Total);

        market.ForbiddenPath = null;
        await SyncAsync(id);
        Assert.Equal((null, 9), ((await StateAsync()).Problem, listing.Stock));
    }

    [Fact]
    public async Task One_broken_product_or_order_does_not_hide_the_others()
    {
        // More than one page of them, and one says nothing about its variants.
        var many = Enumerable.Range(1, 45).Select(i => Shopee.Offer($"Thing {i}", null, 1000, isAlone: i % 5 != 0)).ToList();
        var listing = Shopee.Offer("Dune", _sku, 120_000);
        Shopee.BrokenNumber = many[4].ItemId;
        await ConnectAsync("shopee");
        await SyncAsync(_shopee);
        Assert.Equal((45, 10), ((await StateAsync()).Listings, listing.Stock));
        Shopee.BrokenNumber = null;
        await _shop.PostAsync($"/api/marketplaces/{_shopee}/read-again", new { });
        await SyncAsync(_shopee);
        Assert.Equal(46, (await StateAsync()).Listings);

        // Now it is known, and stays so when it is silent once more. What is really gone goes.
        Shopee.BrokenNumber = many[4].ItemId;
        Shopee.Listings.TryRemove((many[0].ItemId, many[0].ModelId), out _);
        await _shop.PostAsync($"/api/marketplaces/{_shopee}/read-again", new { });
        await SyncAsync(_shopee);
        Assert.Equal(45, (await StateAsync()).Listings);

        var (bad, good) = (Shopee.Buy(new SimulatedLine(listing, 1, 120_000)), Shopee.Buy(new SimulatedLine(listing, 2, 120_000)));
        Shopee.BrokenNumber = bad.Number;
        await SyncAsync(_shopee);
        Assert.Equal(240_000m, (await OrderAsync(good)).Total);
        Assert.Contains("broken", Assert.Single((await StateAsync()).ToHelp).Problem);
        Shopee.BrokenNumber = null;
        await SyncAsync(_shopee);
        Assert.Equal((10m, 7m), await StockAsync());
        Assert.Empty((await StateAsync()).ToHelp);
    }

    /// <summary>Everything else of the server waits while a round is at work, so a big shop takes several.</summary>
    [Fact]
    public async Task A_long_list_takes_several_rounds_and_orders_do_not_wait_for_it()
    {
        for (var i = 0; i < 50; i++)
        {
            Shopee.Offer($"Thing {i}", null, 1000, isAlone: false);
        }

        await ConnectAsync("shopee");
        Shopee.OnRequest = () => _shop.Factory.Clock.Skip(TimeSpan.FromSeconds(6));
        Assert.Equal(TimeSpan.FromSeconds(1), await HandleAsync(_shopee));
        Assert.InRange((await StateAsync()).Listings, 1, 49);
        var listing = Shopee.Offer("Dune", _sku, 120_000);
        var bought = Shopee.Buy(new SimulatedLine(listing, 1, 120_000));
        Assert.Equal(TimeSpan.FromSeconds(1), await HandleAsync(_shopee));
        Assert.Equal(120_000m, (await OrderAsync(bought)).Total);
        Assert.InRange((await StateAsync()).Listings, 1, 50);
        for (var i = 0; i < 5; i++)
        {
            await SyncAsync(_shopee);
        }

        Assert.Equal((51, 9), ((await StateAsync()).Listings, listing.Stock));
        Assert.Equal(TimeSpan.FromMinutes(1), await HandleAsync(_shopee));
    }

    [Fact]
    public async Task The_stock_there_is_corrected()
    {
        var listing = Shopee.Offer("Dune", _sku, 120_000);
        await ConnectAsync("shopee");
        await SyncAsync(_shopee);
        Assert.Equal(10, listing.Stock);
        // An unpaid order there gave its piece back, or somebody typed a number.
        listing.Stock = 11;
        await SyncAsync(_shopee);
        Assert.Equal(11, listing.Stock);
        await _shop.PostAsync($"/api/marketplaces/{_shopee}/read-again", new { });
        await SyncAsync(_shopee);
        Assert.Equal(10, listing.Stock);
        // Nothing is sent that is there already.
        var asked = Shopee.Requests.Count(r => r.Contains("update_stock", StringComparison.Ordinal));
        await _shop.PostAsync($"/api/marketplaces/{_shopee}/read-again", new { });
        await SyncAsync(_shopee);
        Assert.Equal(asked, Shopee.Requests.Count(r => r.Contains("update_stock", StringComparison.Ordinal)));

        // Nobody can buy there what is not sold here any more, and what never belonged to this shop stays as it is.
        var foreign = Shopee.Offer("Something else", null, 50_000);
        foreign.Stock = 7;
        await _shop.PostAsync($"/api/variants/{_book}/archive", new { });
        await _shop.PostAsync($"/api/marketplaces/{_shopee}/read-again", new { });
        await SyncAsync(_shopee);
        Assert.Equal((0, 7), (listing.Stock, foreign.Stock));
    }

    /// <summary>The refresh token works once, so a second round with the old one would end the consent.</summary>
    [Fact]
    public async Task Two_rounds_do_not_use_the_same_tokens()
    {
        Shopee.Offer("Dune", _sku, 120_000);
        await ConnectAsync("shopee");
        await SyncAsync(_shopee);
        _shop.Factory.Clock.Skip(TimeSpan.FromHours(4));
        var pauses = await _shop.Database.OverlapAsync($"SELECT 1 FROM marketplace_shops WHERE id = '{_shopee}' FOR UPDATE", () => HandleAsync(_shopee), () => HandleAsync(_shopee));
        Assert.Single(pauses, TimeSpan.FromSeconds(10));
        var state = await StateAsync();
        Assert.Equal((false, null), (state.NeedsConsent, state.Problem));
        Assert.Equal(TimeSpan.FromMinutes(1), await HandleAsync(_shopee));
    }

    [Fact]
    public async Task The_same_shop_goes_on_after_a_short_break()
    {
        var (listing, strange) = (Shopee.Offer("Dune", _sku, 120_000), Shopee.Offer("Something else", null, 50_000));
        await ConnectAsync("shopee");
        await SyncAsync(_shopee);
        var (byHand, waiting) = (Shopee.Buy(new SimulatedLine(listing, 1, 120_000)), Shopee.Buy(new SimulatedLine(strange, 1, 50_000)));
        await SyncAsync(_shopee);
        await _shop.Owner.ConfirmAsync();
        await _shop.PostAsync($"/api/marketplaces/{_shopee}/remove", new { });
        var orderId = (await OrderAsync(byHand)).Id;
        var sent = await _shop.PostAsync("/api/shipments", new { id = Guid.NewGuid(), orderId, carrier = "Fast Post" });
        Assert.True(sent.Status < HttpStatusCode.BadRequest, sent.Body);
        var between = Shopee.Buy(new SimulatedLine(listing, 2, 120_000));
        _shop.Factory.Clock.Skip(TimeSpan.FromHours(3));

        var next = Guid.NewGuid();
        await ConnectAsync("shopee", next);
        await SyncAsync(next);
        Assert.Equal(240_000m, (await OrderAsync(between)).Total);
        Assert.Equal(waiting.Number, Assert.Single((await StateAsync()).ToHelp).Number);
        // It also finishes what somebody sent by hand.
        Shopee.Move(byHand, "COMPLETED");
        await SyncAsync(next);
        Assert.Equal(("Completed", "Paid"), ((await OrderAsync(byHand)).Status, (await OrderAsync(byHand)).PaymentStatus));

        // After a long time, only what people said about its goods still counts.
        await _shop.Owner.ConfirmAsync();
        await _shop.PostAsync($"/api/marketplaces/{next}/remove", new { });
        var old = Shopee.Buy(new SimulatedLine(listing, 1, 120_000));
        _shop.Factory.Clock.Skip(TimeSpan.FromMinutes(5));
        await _shop.Database.ExecuteAsync("UPDATE marketplace_shops SET removed_at = removed_at - interval '2 days'");
        var last = Guid.NewGuid();
        await ConnectAsync("shopee", last);
        await SyncAsync(last);
        Assert.Equal((2, 0), ((await StateAsync()).Listings, (await StateAsync()).ToHelp.Count));
        Assert.Equal(0, await _shop.CountAsync("marketplace_orders", $"number = '{old.Number}'"));
        await _shop.CheckBooksAsync();
    }

    private async Task<OrderResponse> BuyAndReadAsync(SimulatedListing listing)
    {
        var bought = Shopee.Buy(new SimulatedLine(listing, 1, listing.Price));
        await SyncAsync(_shopee);
        return await OrderAsync(bought);
    }

    /// <summary>As a browser does it: the page of the marketplace sends the owner back with a code.</summary>
    private async Task ConnectAsync(string provider, Guid? newId = null)
    {
        var (market, id) = provider == "shopee" ? (Shopee, newId ?? _shopee) : (TikTok, newId ?? _tikTok);
        await _shop.Owner.ConfirmAsync();
        var prepared = await _shop.PostAsync("/api/marketplaces", new { id, provider, environment = "Practice", appId = SimulatedMarket.AppId, serviceId = provider == "shopee" ? null : SimulatedMarket.ServiceId, appSecret = market.AppSecret });
        Assert.True(prepared.Status == HttpStatusCode.OK, prepared.Body);
        using var browser = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false });
        using var page = await browser.GetAsync(prepared.Read<string>());
        Assert.Equal(HttpStatusCode.Redirect, page.StatusCode);
        var back = HttpUtility.ParseQueryString(page.Headers.Location!.Query);
        Assert.Equal(id.ToString(), back["marketplace"] ?? back["state"]);
        var opened = await _shop.PostAsync($"/api/marketplaces/{id}/open", new { code = back["code"], shopNumber = back["shop_id"] });
        Assert.True(opened.Status == HttpStatusCode.NoContent, opened.Body);
    }

    private Task SyncAsync(Guid id) => HandleAsync(id);

    private async Task<TimeSpan?> HandleAsync(Guid id)
    {
        await using var scope = _shop.Factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetServices<IOutboxHandler>().Single(h => h.Kind == "marketplace-sync").HandleAsync(id, 1, CancellationToken.None);
    }

    private async Task<ConnectedMarketplace> StateAsync() => (await _shop.GetAsync<MarketplacesResponse>("/api/marketplaces")).Connected.Single();

    private async Task<OrderResponse> OrderAsync(SimulatedMarketOrder order) => await _shop.GetOrderAsync(await _shop.Database.QueryAsync<Guid>($"SELECT id FROM marketplace_orders WHERE number = '{order.Number}' ORDER BY created_at DESC LIMIT 1"));

    private async Task<(decimal OnHand, decimal Available)> StockAsync() => (await _shop.GetAsync<List<StockLevelResponse>>("/api/stock-levels")).Where(l => l.VariantId == _book).Select(l => (l.OnHand, l.OnHand - l.Reserved)).Single();
}
