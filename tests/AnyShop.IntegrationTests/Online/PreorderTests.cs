using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Catalog.Application.Products;
using AnyShop.Modules.Orders.Application.Online.GetOnlineOrders;
using AnyShop.Modules.Orders.Application.Online.QuoteCart;
using AnyShop.Modules.Orders.Application.Online.TrackOrder;

namespace AnyShop.IntegrationTests.Online;

/// <summary>A part of the money first (rule 5.25), and the goods later (rule 5.26).</summary>
public sealed class PreorderTests : IAsyncLifetime
{
    private Shop _shop = null!;
    private Guid _book;
    private SoftwareAuthenticator _device = null!;

    public async ValueTask InitializeAsync()
    {
        _shop = await Shop.StartAsync();
        _device = await _shop.OpenWebShopAsync();
        _book = await _shop.AddBookAsync();
    }

    public ValueTask DisposeAsync() => _shop.DisposeAsync();

    [Fact]
    public async Task A_customer_pays_a_part_first_and_the_rest_at_the_counter()
    {
        await _shop.ReceiveAsync(_book, 5, 50_000);
        Assert.Equal("deposit_changed", (await PlaceAsync(1, 24_000)).Reply.ErrorCode);
        await _shop.SetAsync("web-deposit", 30);
        Assert.Equal(24_000, (await QuoteAsync(1)).Deposit);
        Assert.Equal("deposit_changed", (await PlaceAsync(1, 10_000)).Reply.ErrorCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PlaceAsync(1, 24_000, "OnReceipt")).Reply.Status);
        var (reply, order) = await PlaceAsync(1, 24_000);
        Assert.True(reply.Status == HttpStatusCode.Created, reply.Body);

        // The code for the bank asks for the deposit and not for everything.
        var tracked = await _shop.TrackAsync(order);
        Assert.Equal(("WaitingForPayment", 24_000m, 80_000m, 24_000m), (tracked.Stage, tracked.DueNow, tracked.AmountDue, tracked.Transfer!.Amount));
        Assert.Equal(HttpStatusCode.OK, (await _shop.RecordTransferAsync(order, 20_000)).Status);
        Assert.Equal(4_000, (await _shop.TrackAsync(order)).DueNow);
        await _shop.RecordTransferAsync(order, 4_000);
        tracked = await _shop.TrackAsync(order);
        Assert.Equal(("Preparing", 0m, 56_000m, null), (tracked.Stage, tracked.DueNow, tracked.AmountDue, tracked.Transfer));

        var handedOver = await _shop.PostAsync($"/api/online-orders/{order.Id}/hand-over", new { expectedAmount = 56_000 });
        Assert.True(handedOver.Status == HttpStatusCode.OK, handedOver.Body);
        var done = await _shop.GetOrderAsync(order);
        Assert.Equal(("Completed", "Paid", 0m), (done.Status, done.PaymentStatus, done.Owed));
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task A_deposit_goes_back_with_the_order_and_expires_without_money()
    {
        await _shop.ReceiveAsync(_book, 5, 50_000);
        await _shop.SetAsync("web-deposit", 30);
        var (_, paid) = await PlaceAsync(1, 24_000);
        var (_, forgotten) = await PlaceAsync(1, 24_000);
        await _shop.RecordTransferAsync(paid, 24_000);
        _shop.Factory.Clock.Skip(TimeSpan.FromHours(25));
        await _shop.Owner.SignInAsync(_device);
        await _shop.ExpireOrdersAsync();
        Assert.Equal(("Confirmed", "Cancelled"), ((await _shop.GetOrderAsync(paid)).Status, (await _shop.GetOrderAsync(forgotten)).Status));
        Assert.Equal(HttpStatusCode.OK, (await _shop.PostAsync($"/api/online-orders/{paid.Id}/cancel", new { reason = "Changed my mind" })).Status);
        Assert.Equal(24_000, (await _shop.GetOrderAsync(paid)).Owed);
        Assert.Equal((5m, 0m), await _shop.StockOfAsync(_book));
        await _shop.CheckBooksAsync();
    }

    /// <summary>Two people at the counter must not take the same deposit.</summary>
    [Fact]
    public async Task The_staff_agree_on_a_deposit_and_take_it_in_cash_once()
    {
        await _shop.ReceiveAsync(_book, 5, 50_000);
        var order = Written(1, 80_000, 30_000);
        Assert.Equal(HttpStatusCode.BadRequest, (await _shop.PostAsync("/api/online-orders", Written(1, 80_000, 80_000).Body)).Status);
        var saved = await _shop.PostAsync("/api/online-orders", order.Body);
        Assert.True(saved.Status == HttpStatusCode.Created, saved.Body);
        Assert.Equal("WaitingForPayment", (await _shop.TrackAsync(order)).Stage);
        Task<Reply> TakeAsync(decimal amount, decimal expectedDue) => _shop.PostAsync($"/api/online-orders/{order.Id}/money", new { amount, expectedDue });
        Assert.Equal(HttpStatusCode.BadRequest, (await TakeAsync(80_001, 80_000)).Status);
        var replies = await _shop.Database.OverlapAsync($"SELECT 1 FROM orders WHERE id = '{order.Id}' FOR UPDATE", () => TakeAsync(30_000, 80_000), () => TakeAsync(30_000, 80_000));
        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], replies.Select(r => r.Status).Order());
        Assert.Equal((30_000m, 50_000m), ((await _shop.GetShiftAsync()).Cash.Sales, (await _shop.TrackAsync(order)).AmountDue));
        Assert.Equal("Preparing", (await _shop.TrackAsync(order)).Stage);
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task Whoever_orders_first_gets_the_goods_first()
    {
        var day = DateOnly.FromDateTime(_shop.Factory.Clock.GetUtcNow().UtcDateTime).AddDays(20);
        Assert.Equal("insufficient_stock", (await PlaceAsync(1, null)).Reply.ErrorCode);
        await OfferAsync(3, day);
        var quote = await QuoteAsync(2);
        Assert.Equal((day, 3m, true), (quote.Lines[0].ExpectedOn, quote.Lines[0].Available, quote.Arrives.From >= day));
        var (reply, first) = await PlaceAsync(2, null);
        Assert.True(reply.Status == HttpStatusCode.Created, reply.Body);
        var (_, second) = await PlaceAsync(1, null);
        Assert.Equal("insufficient_stock", (await PlaceAsync(1, null)).Reply.ErrorCode);
        Assert.Equal((day, true), (await SummaryAsync(first)) is var s ? (s.WaitsFor, s.MissesGoods) : default);

        // Two books come. They belong to the first order, and neither the counter nor the second one gets them.
        await _shop.ReceiveAsync(_book, 2, 50_000);
        Assert.Equal("insufficient_stock", (await _shop.SellAsync(Guid.NewGuid(), 80_000, (_book, 1))).ErrorCode);
        Assert.Equal((false, true), ((await SummaryAsync(first)).MissesGoods, (await SummaryAsync(second)).MissesGoods));
        foreach (var order in new[] { first, second })
        {
            await _shop.RecordTransferAsync(order, order == first ? 160_000 : 80_000);
        }

        // The money is there, and the goods still take their time.
        Assert.True((await _shop.TrackAsync(second)).Arrives!.From >= day);
        Assert.Equal(HttpStatusCode.OK, (await _shop.PostAsync($"/api/online-orders/{first.Id}/hand-over", new { expectedAmount = 0 })).Status);
        Assert.Equal("insufficient_stock", (await _shop.PostAsync($"/api/online-orders/{second.Id}/hand-over", new { expectedAmount = 0 })).ErrorCode);
        await _shop.ReceiveAsync(_book, 1, 50_000);
        Assert.Equal(HttpStatusCode.OK, (await _shop.PostAsync($"/api/online-orders/{second.Id}/hand-over", new { expectedAmount = 0 })).Status);
        Assert.Equal((0m, 0m), await _shop.StockOfAsync(_book));

        // Nobody knew the cost when they ordered. It is known when the goods leave, and stays from then on.
        Assert.Equal(50_000, (await _shop.GetOrderAsync(second)).Lines[0].UnitCost);
        await Assert.ThrowsAnyAsync<Exception>(() => _shop.Database.ExecuteAsync("UPDATE order_lines SET unit_cost = 1"));
        await Assert.ThrowsAnyAsync<Exception>(() => _shop.Database.ExecuteAsync("DELETE FROM order_lines"));
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task The_last_place_on_the_list_is_given_once_and_needs_a_deposit()
    {
        await OfferAsync(1, new DateOnly(2030, 1, 1));
        await _shop.SetAsync("web-deposit", 50);
        Assert.DoesNotContain(Modules.Orders.Domain.Online.PaymentChoice.OnReceipt, (await QuoteAsync(1)).PaymentChoices);
        Assert.Contains("deposit", (await PlaceAsync(1, null, "OnReceipt")).Reply.Body);
        var replies = await _shop.Database.OverlapAsync($"SELECT 1 FROM variants WHERE id = '{_book}' FOR UPDATE",
            async () => (await PlaceAsync(1, 40_000)).Reply, async () => (await PlaceAsync(1, 40_000)).Reply);
        Assert.Equal([HttpStatusCode.Created, HttpStatusCode.Conflict], replies.Select(r => r.Status).Order());
        Assert.Equal((0m, 1m), await _shop.StockOfAsync(_book));

        var phone = await _shop.AddPhoneAsync(5_000_000);
        var product = (await _shop.GetAsync<List<ProductResponse>>("/api/products")).Single(p => p.Variants.Any(v => v.Id == phone));
        Assert.Contains("counted by quantity", (await _shop.Owner.SendAsync(HttpMethod.Put, $"/api/products/{product.Id}", new { product.Name, isOnline = true, preorderMost = 1, expectedOn = "2030-01-01" })).Body);
        await _shop.CheckBooksAsync();
    }

    private async Task OfferAsync(decimal most, DateOnly expectedOn)
    {
        var product = (await _shop.GetAsync<List<ProductResponse>>("/api/products")).Single(p => p.Variants.Any(v => v.Id == _book));
        var reply = await _shop.Owner.SendAsync(HttpMethod.Put, $"/api/products/{product.Id}", new { product.Name, isOnline = true, preorderMost = most, expectedOn });
        Assert.True(reply.Status == HttpStatusCode.OK, reply.Body);
        var shown = await _shop.GetAsync<JsonElement>($"/api/web-shop/products/{product.Slug}");
        Assert.Equal(expectedOn.ToString("yyyy-MM-dd"), shown.GetProperty("variants")[0].GetProperty("expectedOn").GetString());
    }

    private async Task<CartResponse> QuoteAsync(decimal quantity) =>
        (await _shop.PostAsync("/api/web-shop/cart", new { lines = new[] { new { variantId = _book, quantity } }, delivery = "Pickup" })).Read<CartResponse>();

    private async Task<(Reply Reply, WebOrder Order)> PlaceAsync(decimal quantity, decimal? deposit, string payment = "BankTransfer")
    {
        var order = WebShopClient.NewOrder(quantity * 80_000, [(_book, quantity)], "Pickup", payment);
        return (await _shop.PlaceAsync(order with { Body = With(order.Body, deposit) }), order);
    }

    private WebOrder Written(decimal quantity, decimal total, decimal deposit)
    {
        var order = WebShopClient.NewOrder(total, [(_book, quantity)], "Pickup");
        var body = With(order.Body, deposit);
        body["source"] = "Phone";
        return order with { Body = body };
    }

    private static JsonObject With(object body, decimal? deposit)
    {
        var json = JsonSerializer.SerializeToNode(body, JsonSerializerOptions.Web)!.AsObject();
        json["deposit"] = deposit;
        return json;
    }

    private async Task<OnlineOrderSummary> SummaryAsync(WebOrder order) => (await _shop.GetAsync<List<OnlineOrderSummary>>("/api/online-orders?open=true")).Single(o => o.Id == order.Id);
}
