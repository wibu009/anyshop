using System.Net;
using AnyShop.Common.Application.Access;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Catalog.Application.Products;
using AnyShop.Modules.Orders.Application.Online.GetOnlineOrders;
using AnyShop.Modules.Orders.Application.Online.QuoteCart;
using AnyShop.Modules.Orders.Application.Orders.GetOrder;
using static AnyShop.IntegrationTests.Abstractions.WebShopClient;

namespace AnyShop.IntegrationTests.Online;

/// <summary>Orders that the staff write down for a customer who calls or writes a message (rule 5.20).</summary>
public sealed class StaffOrderTests : IAsyncLifetime
{
    private Shop _shop = null!;

    public async ValueTask InitializeAsync() => _shop = await Shop.StartAsync();

    public ValueTask DisposeAsync() => _shop.DisposeAsync();

    [Fact]
    public async Task An_order_by_phone_goes_the_same_way_as_one_from_the_web_shop()
    {
        await _shop.OpenWebShopAsync();
        await _shop.SetAsync("web-delivery-fee", 30_000);
        await _shop.SetAsync("web-hours-to-confirm", 5);
        var book = await _shop.AddBookAsync(stock: 5);
        var clerk = await _shop.AddStaffAsync([Permission.ManageOnlineOrders, Permission.ViewOrders]);
        var quote = (await clerk.Client.SendAsync(HttpMethod.Post, "/api/online-orders/quote", new { lines = Lines(book, 2), delivery = "Delivery" })).Read<CartResponse>();
        Assert.Equal((160_000m, 30_000m, 190_000m), (quote.GoodsTotal, quote.DeliveryFee, quote.Total));

        var order = Write(190_000, book, 2, source: "Zalo");
        var saved = await clerk.Client.SendAsync(HttpMethod.Post, "/api/online-orders", order.Body);
        Assert.True(saved.Status == HttpStatusCode.Created, saved.Body);
        // The same request again is the same order, and another one with its ID is refused.
        Assert.Equal(HttpStatusCode.OK, (await clerk.Client.SendAsync(HttpMethod.Post, "/api/online-orders", order.Body)).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await clerk.Client.SendAsync(HttpMethod.Post, "/api/online-orders", Write(110_000, book, 1, id: order.Id).Body)).Status);
        Assert.Equal((5, 2), await _shop.StockOfAsync(book));

        var response = await _shop.GetOrderAsync(order);
        // The shop knows about it already, so it does not end by itself.
        Assert.Equal(("Zalo", null, clerk.Account.Email), (response.Online!.Source, response.Online.ConfirmBefore, response.Actor.Name));
        Assert.Equal("Zalo", Assert.Single(await _shop.GetAsync<List<OnlineOrderSummary>>("/api/online-orders?open=true")).Source);
        // The link works for the customer.
        Assert.Equal(("Preparing", 190_000m), await _shop.TrackAsync(order) is var tracked ? (tracked.Stage, tracked.AmountDue) : default);

        var shipment = await _shop.SendAsync(order);
        await _shop.ReportAsync(shipment, "Delivered");
        Assert.Equal(("Completed", "Paid"), await _shop.GetOrderAsync(order) is var done ? (done.Status, done.PaymentStatus) : default);
        Assert.Equal((3, 0), await _shop.StockOfAsync(book));
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task The_staff_sell_what_is_not_in_the_web_shop_and_while_it_is_closed()
    {
        var phone = await _shop.AddPhoneAsync(5_000_000, "S-1", "S-2");
        var product = (await _shop.GetAsync<List<ProductResponse>>("/api/products")).Single(p => p.Variants.Any(v => v.Id == phone));
        var hidden = await _shop.Owner.SendAsync(HttpMethod.Put, $"/api/products/{product.Id}", new { name = product.Name, isOnline = false, imageIds = Array.Empty<Guid>(), description = "" });
        Assert.True(hidden.Status == HttpStatusCode.OK, hidden.Body);

        Assert.Equal(HttpStatusCode.NotFound, (await _shop.PlaceAsync(NewOrder(10_000_000, [(phone, 2)]))).Status);
        var order = Write(10_000_000, phone, 2);
        var reply = await _shop.PostAsync("/api/online-orders", order.Body);
        Assert.True(reply.Status == HttpStatusCode.Created, reply.Body);
        Assert.Equal(["S-1", "S-2"], (await _shop.GetOrderAsync(order)).Lines.Select(l => l.Serial).Order());
        Assert.Equal("insufficient_stock", (await _shop.PostAsync("/api/online-orders", Write(5_000_000, phone, 1).Body)).ErrorCode);
        // Its customer can still follow it.
        Assert.Equal("Preparing", (await _shop.TrackAsync(order)).Stage);
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task A_discount_stays_within_the_limit_of_whoever_gives_it()
    {
        await _shop.SetAsync("max-discount-percent", 50);
        var book = await _shop.AddBookAsync(price: 100_000, stock: 5);
        var clerk = await _shop.AddStaffAsync([Permission.ManageOnlineOrders], maxDiscountPercent: 10);
        Task<Reply> TakeAsync(decimal total, object discount, string? reason) =>
            clerk.Client.SendAsync(HttpMethod.Post, "/api/online-orders", Write(total, book, 1, discount: discount, reason: reason).Body);
        var tooMuch = await TakeAsync(80_000, new { percent = 20 }, "Regular");
        Assert.Equal(HttpStatusCode.BadRequest, tooMuch.Status);
        Assert.Contains("at most 10%", tooMuch.Body, StringComparison.Ordinal);
        var order = Write(90_000, book, 1, discount: new { percent = 10 }, reason: "Regular");
        Assert.Equal(HttpStatusCode.Created, (await clerk.Client.SendAsync(HttpMethod.Post, "/api/online-orders", order.Body)).Status);
        Assert.Equal((90_000m, "Regular"), await _shop.GetOrderAsync(order) is var saved ? (saved.Total, saved.DiscountReason) : default);
        // The browser of a customer cannot ask for one.
        await _shop.OpenWebShopAsync(withBankAccount: false);
        var visitor = Write(90_000, book, 1, discount: new { percent = 10 }, reason: "Regular");
        Assert.Equal("total_changed", (await _shop.PlaceAsync(visitor)).ErrorCode);
    }

    [Fact]
    public async Task Only_staff_of_the_location_with_the_right_permission_write_down_orders()
    {
        var book = await _shop.AddBookAsync(stock: 5);
        var body = Write(80_000, book, 1).Body;
        Assert.Equal(HttpStatusCode.Unauthorized, (await _shop.Factory.CreateBrowser().SendAsync(HttpMethod.Post, "/api/online-orders", body)).Status);
        var cashier = await _shop.AddStaffAsync([Permission.Sell]);
        Assert.Equal(HttpStatusCode.Forbidden, (await cashier.Client.SendAsync(HttpMethod.Post, "/api/online-orders", body)).Status);
        var elsewhere = await _shop.AddStaffAsync([Permission.ManageOnlineOrders], locationId: await _shop.AddLocationAsync());
        Assert.NotEqual(HttpStatusCode.Created, (await elsewhere.Client.SendAsync(HttpMethod.Post, "/api/online-orders", body)).Status);
        foreach (var source in new[] { "Web", null })
        {
            Assert.Contains("\"source\"", (await _shop.PostAsync("/api/online-orders", Write(80_000, book, 1, source: source).Body)).Body, StringComparison.Ordinal);
        }

        Assert.Equal((5, 0), await _shop.StockOfAsync(book));
    }

    [Fact]
    public async Task The_last_piece_goes_to_the_phone_the_web_shop_or_the_counter_and_never_to_two()
    {
        await _shop.OpenWebShopAsync(withBankAccount: false);
        var book = await _shop.AddBookAsync(stock: 1);
        var replies = await _shop.Database.OverlapAsync($"SELECT 1 FROM variants WHERE id = '{book}' FOR UPDATE",
            () => _shop.PostAsync("/api/online-orders", Write(80_000, book, 1).Body),
            () => _shop.PostAsync("/api/online-orders", Write(80_000, book, 1).Body),
            () => _shop.PlaceAsync(NewOrder(80_000, [(book, 1)])),
            () => _shop.SellAsync(Guid.NewGuid(), 80_000, (book, 1)));
        Assert.Single(replies, r => r.Status == HttpStatusCode.Created);
        var (onHand, reserved) = await _shop.StockOfAsync(book);
        Assert.Equal(0, onHand - reserved);
        await _shop.CheckBooksAsync();
    }

    private static object[] Lines(Guid variantId, decimal quantity) => [new { variantId, quantity }];

    private static WebOrder Write(decimal expectedTotal, Guid variantId, decimal quantity, string? source = "Phone", object? discount = null, string? reason = null, Guid? id = null)
    {
        var (orderId, trackingToken) = (id ?? Guid.NewGuid(), NewToken());
        return new WebOrder(orderId, trackingToken, new
        {
            id = orderId, lines = Lines(variantId, quantity), delivery = "Delivery", payment = "OnReceipt", trackingToken, expectedTotal, source, discount, discountReason = reason,
            contact = new { name = "Lan", phone = "0912345678", address = "1 Test Street" },
        });
    }
}
