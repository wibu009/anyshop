using AnyShop.IntegrationTests.Identity;
using AnyShop.Modules.Orders.Application.Online;
using AnyShop.Modules.Orders.Application.Online.TrackOrder;
using AnyShop.Modules.Orders.Application.Orders.GetOrder;
using AnyShop.Modules.Storefront.Application;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Security.Cryptography;

namespace AnyShop.IntegrationTests.Abstractions;

/// <summary>What a customer sends when ordering. The browser makes the ID and the secret.</summary>
public sealed record WebOrder(Guid Id, string Token, object Body);

/// <summary>A visitor of the web shop, without an account.</summary>
public static class WebShopClient
{
    public static readonly object PayoutAccount = new { bankName = "Test Bank", bankCode = "970403", accountNumber = "0011012345678", holder = "ANY SHOP" };

    /// <summary>Opens the web shop with a bank account. The owner gets a passkey on the way.</summary>
    public static async Task<SoftwareAuthenticator> OpenWebShopAsync(this Shop shop, bool withBankAccount = true)
    {
        var device = new SoftwareAuthenticator();
        if (withBankAccount)
        {
            await shop.Owner.ConfirmAsync();
            await shop.Owner.AddPasskeyAsync(device);
            var changed = await shop.Owner.SendAsync(HttpMethod.Put, "/api/security/payout-account", PayoutAccount);
            Assert.True(changed.Status == HttpStatusCode.OK, changed.Body);
        }

        await shop.Owner.PublishAsync(new Change("features", WebShopFeature.Key, new { enabled = true }));
        return device;
    }

    public static string NewToken() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    public static WebOrder NewOrder(
        decimal expectedTotal, (Guid VariantId, decimal Quantity)[] lines, string delivery = "Delivery", string payment = "OnReceipt",
        string? phone = null, object? contact = null, Guid? id = null)
    {
        var (orderId, token) = (id ?? Guid.NewGuid(), NewToken());
        // A phone number of their own, because one person can only have a few open orders.
        phone ??= $"09{RandomNumberGenerator.GetInt32(10_000_000, 99_999_999)}";
        return new WebOrder(orderId, token, new
        {
            id = orderId, lines = lines.Select(l => new { l.VariantId, l.Quantity }), delivery, payment, trackingToken = token, expectedTotal,
            contact = contact ?? new { name = "Lan", phone, address = "1 Test Street", note = "Ring twice" },
        });
    }

    public static Task<Reply> PlaceAsync(this Shop shop, WebOrder order) =>
        shop.Factory.CreateBrowser().SendAsync(HttpMethod.Post, "/api/web-shop/orders", order.Body);

    public static async Task<WebOrder> PlaceOkAsync(
        this Shop shop, decimal expectedTotal, (Guid VariantId, decimal Quantity)[] lines, string delivery = "Delivery", string payment = "OnReceipt",
        string? phone = null)
    {
        var order = NewOrder(expectedTotal, lines, delivery, payment, phone);
        var reply = await shop.PlaceAsync(order);
        Assert.True(reply.Status == HttpStatusCode.Created, reply.Body);
        return order;
    }

    public static async Task<TrackedOrderResponse> TrackAsync(this Shop shop, WebOrder order) =>
        (await shop.Factory.CreateBrowser().SendAsync(HttpMethod.Post, "/api/web-shop/orders/track", new { order.Token })).Read<TrackedOrderResponse>();

    public static Task<OrderResponse> GetOrderAsync(this Shop shop, WebOrder order) => shop.GetAsync<OrderResponse>($"/api/orders/{order.Id}");

    public static Task<Reply> RecordTransferAsync(this Shop shop, WebOrder order, decimal amount, Guid? id = null, string? reference = null) =>
        shop.PostAsync("/api/bank-transfers", new { id = id ?? Guid.NewGuid(), orderId = order.Id, amount, reference });

    /// <summary>Gives the order to a carrier. Returns the ID of the shipment.</summary>
    public static async Task<Guid> SendAsync(this Shop shop, WebOrder order)
    {
        var id = Guid.NewGuid();
        var reply = await shop.PostAsync("/api/shipments", new { id, orderId = order.Id, carrier = "Fast Post", trackingCode = "FP1" });
        Assert.True(reply.Status == HttpStatusCode.OK, reply.Body);
        return id;
    }

    public static Task<Reply> ReportAsync(this Shop shop, Guid shipmentId, string report, string? reason = null) =>
        shop.PostAsync($"/api/shipments/{shipmentId}/report", new { report, reason });

    public static async Task ExpireOrdersAsync(this Shop shop)
    {
        await using var scope = shop.Factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IOrderWorker>().ForgetPositionsAsync(CancellationToken.None);
        foreach (var id in await scope.ServiceProvider.GetRequiredService<IOrderWorker>().GetExpiredAsync(CancellationToken.None))
        {
            await using var each = shop.Factory.Services.CreateAsyncScope();
            await each.ServiceProvider.GetRequiredService<IOrderWorker>().ExpireAsync(id, CancellationToken.None);
        }
    }

    public static async Task<(decimal OnHand, decimal Reserved)> StockOfAsync(this Shop shop, Guid variantId) =>
        (await shop.Database.QueryAsync<decimal>($"SELECT coalesce(sum(on_hand), 0) FROM stock_levels WHERE variant_id = '{variantId}'"),
            await shop.Database.QueryAsync<decimal>($"SELECT coalesce(sum(reserved), 0) FROM stock_levels WHERE variant_id = '{variantId}'"));
}
