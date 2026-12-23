using System.Net;
using AnyShop.Common.Application.Access;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.IntegrationTests.Identity;
using AnyShop.Modules.Orders.Application.Online.GetDeliveryCash;
using AnyShop.Modules.Orders.Application.Online.GetOnlineOrders;
using AnyShop.Modules.Orders.Application.Online.GetSettlements;
using AnyShop.Modules.Orders.Application.Online.QuoteCart;
using AnyShop.Modules.Orders.Application.Orders.GetOrder;
using static AnyShop.IntegrationTests.Abstractions.WebShopClient;

namespace AnyShop.IntegrationTests.Online;

/// <summary>What the review of the web shop found: money that nobody saw, and pieces that lost their order.</summary>
public sealed class OnlineMoneyTests : IAsyncLifetime
{
    private Shop _shop = null!;
    private SoftwareAuthenticator _device = null!;

    public async ValueTask InitializeAsync()
    {
        _shop = await Shop.StartAsync();
        _device = await _shop.OpenWebShopAsync();
    }

    public ValueTask DisposeAsync() => _shop.DisposeAsync();

    /// <summary>Rule 1.3: tax is rounded for every line, and every piece with a serial number is a line.</summary>
    [Fact]
    public async Task The_cart_shows_the_total_that_the_order_gets_also_for_single_pieces_with_tax_on_top()
    {
        await _shop.SetAsync("prices-include-tax", false);
        await _shop.AddTypeAsync("phone", new { name = "Phone", trackingMode = "Serial", taxRate = 10, attributes = Array.Empty<object>() });
        var phone = await _shop.AddPhoneAsync(1_005, "A1", "A2", "A3");
        var cart = (await _shop.Factory.CreateBrowser().SendAsync(HttpMethod.Post, "/api/web-shop/cart",
            new { lines = new[] { new { variantId = phone, quantity = 2 } }, delivery = "Pickup" })).Read<CartResponse>();
        Assert.Equal((2_212m, 2m, 2_212m), (cart.Total, Assert.Single(cart.Lines).Quantity, cart.Lines[0].LineTotal));
        await _shop.PlaceOkAsync(2_212, [(phone, 2)], delivery: "Pickup");
    }

    [Theory]
    [InlineData("late")]
    [InlineData("cancelled")]
    [InlineData("overpaid")]
    [InlineData("returned")]
    public async Task An_order_stays_in_the_work_list_while_the_shop_owes_money(string why)
    {
        var order = await _shop.PlaceOkAsync(80_000, [(await _shop.AddBookAsync(stock: 1), 1)], payment: "BankTransfer");
        switch (why)
        {
            case "late":
                await CancelAsync(order);
                await _shop.RecordTransferAsync(order, 80_000);
                break;
            case "cancelled":
                await _shop.RecordTransferAsync(order, 80_000);
                await CancelAsync(order);
                break;
            default:
                await _shop.RecordTransferAsync(order, why == "overpaid" ? 160_000 : 80_000);
                await _shop.ReportAsync(await _shop.SendAsync(order), "Delivered");
                break;
        }

        if (why == "returned")
        {
            await _shop.PostAsync("/api/returns", new
            {
                id = Guid.NewGuid(), orderId = order.Id, refundLater = true,
                lines = new[] { new { orderLineId = (await _shop.GetOrderAsync(order)).Lines[0].Id, quantity = 1, condition = "Resellable" } },
            });
        }

        Assert.Equal(80_000, Assert.Single(await OpenAsync(), o => o.Id == order.Id).Owed);
        await _shop.CheckBooksAsync();
        var refund = Guid.NewGuid();
        await _shop.PostAsync("/api/refund-requests", new { id = refund, orderId = order.Id, amount = 80_000, destination = "123456 at Bank" });
        await _shop.Owner.ConfirmAsync(_device);
        Assert.Equal(HttpStatusCode.OK, (await _shop.Owner.SendAsync(HttpMethod.Post, $"/api/refund-requests/{refund}/approve")).Status);
        Assert.DoesNotContain(await OpenAsync(), o => o.Id == order.Id);
        Assert.Equal(1, await _shop.CountAsync("refunds", $"id = '{refund}'"));
        await _shop.CheckBooksAsync();
    }

    /// <summary>The carrier was told what to collect when it left.</summary>
    [Fact]
    public async Task A_transfer_during_the_delivery_does_not_hide_the_cash_of_the_carrier()
    {
        async Task<(decimal CarrierOwes, decimal ShopOwes)> DeliverAsync(object report)
        {
            var order = await _shop.PlaceOkAsync(80_000, [(await _shop.AddBookAsync(stock: 1), 1)]);
            var shipment = await _shop.SendAsync(order);
            await _shop.RecordTransferAsync(order, 80_000);
            Assert.Equal(HttpStatusCode.OK, (await _shop.PostAsync($"/api/shipments/{shipment}/report", report)).Status);
            return ((await _shop.GetAsync<List<OwedDeliveryCash>>("/api/delivery-cash")).Where(o => o.OrderId == order.Id).Sum(o => o.Amount),
                (await _shop.GetOrderAsync(order)).Online!.Owed);
        }

        Assert.Equal((80_000m, 80_000m), await DeliverAsync(new { report = "Delivered" }));
        Assert.Equal((0m, 0m), await DeliverAsync(new { report = "Delivered", collected = 0 }));
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task What_the_carrier_lost_is_no_stock_but_the_customer_gets_the_money_back()
    {
        var phone = await _shop.AddPhoneAsync(5_000_000, "L1", "L2");
        var order = await _shop.PlaceOkAsync(10_000_000, [(phone, 2)], payment: "BankTransfer");
        await _shop.RecordTransferAsync(order, 10_000_000);
        var shipment = await _shop.SendAsync(order);
        await _shop.ReportAsync(shipment, "Failed", "The parcel is gone");
        var lines = (await _shop.GetOrderAsync(order)).Lines;
        var closed = await _shop.PostAsync($"/api/shipments/{shipment}/came-back", new
        {
            id = Guid.NewGuid(),
            lines = new[] { new { orderLineId = lines[0].Id, quantity = 1, condition = "Lost" }, new { orderLineId = lines[1].Id, quantity = 1, condition = "Resellable" } },
        });
        Assert.True(closed.Status == HttpStatusCode.OK, closed.Body);
        Assert.Equal(("Cancelled", 10_000_000m), (closed.Read<OrderResponse>().Status, closed.Read<OrderResponse>().Online!.Owed));
        Assert.Equal((1, 0), await _shop.StockOfAsync(phone));
        Assert.Equal(1, await _shop.CountAsync("stock_units", "status = 'Lost'"));
        await _shop.CheckBooksAsync();

        // At the counter, goods are either there or not taken back.
        var sale = await _shop.SellOkAsync(await _shop.AddBookAsync(stock: 1));
        Assert.Equal(HttpStatusCode.BadRequest, (await _shop.PostAsync("/api/returns", new
        {
            id = Guid.NewGuid(), orderId = sale.Id, lines = new[] { new { orderLineId = sale.Lines[0].Id, quantity = 1, condition = "Lost" } },
        })).Status);
    }

    [Fact]
    public async Task A_piece_that_was_lost_and_found_still_belongs_to_its_order()
    {
        var phone = await _shop.AddPhoneAsync(5_000_000, "S1", "S2");
        var order = await _shop.PlaceOkAsync(5_000_000, [(phone, 1)]);
        var held = (await _shop.GetOrderAsync(order)).Lines.Single().Serial!;
        await CountAsync(phone, held == "S1" ? "S2" : "S1");
        await CountAsync(phone, "S1", "S2");
        await _shop.CheckBooksAsync();
        Assert.Equal("serial_reserved", (await _shop.SellSerialAsync(phone, held, 5_000_000)).ErrorCode);
        await _shop.SendAsync(order);
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task A_piece_that_breaks_while_an_order_holds_it_can_be_written_off()
    {
        var phone = await _shop.AddPhoneAsync(5_000_000, "W1");
        var order = await _shop.PlaceOkAsync(5_000_000, [(phone, 1)]);
        var broken = await _shop.PostAsync("/api/stock-write-offs", new
        {
            id = Guid.NewGuid(), locationId = _shop.LocationId, reason = "Damaged", lines = new[] { new { variantId = phone, serial = "W1" } },
        });
        Assert.True(broken.Status == HttpStatusCode.Created, broken.Body);
        Assert.NotEqual(HttpStatusCode.OK, (await _shop.PostAsync("/api/shipments", new { id = Guid.NewGuid(), orderId = order.Id, carrier = "X" })).Status);
        await CancelAsync(order);
        Assert.Equal((0, 0), await _shop.StockOfAsync(phone));
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task The_limit_of_a_role_counts_all_transfers_of_an_order_and_approvers_see_where_the_money_goes()
    {
        var order = await _shop.PlaceOkAsync(80_000, [(await _shop.AddBookAsync(stock: 1), 1)], payment: "BankTransfer");
        await _shop.RecordTransferAsync(order, 80_000);
        await CancelAsync(order);
        var boss = await _shop.AddStaffAsync([Permission.ApproveRefunds], maxRefund: 50_000);
        async Task<Reply> RefundAsync()
        {
            var id = Guid.NewGuid();
            await _shop.PostAsync("/api/refund-requests", new { id, orderId = order.Id, amount = 40_000, destination = "998877 at Bank" });
            return await boss.Client.SendAsync(HttpMethod.Post, $"/api/refund-requests/{id}/approve");
        }

        Assert.Equal("998877 at Bank", (await RefundAsync()).Read<OrderResponse>().Online!.RefundRequests[0].Destination);
        Assert.Equal("refund_over_limit", (await RefundAsync()).ErrorCode);
        Assert.Equal(1, await _shop.CountAsync("audit_entries", "summary LIKE '%…877%'"));
    }

    [Fact]
    public async Task A_payout_that_is_too_small_needs_a_reason_and_stays_visible()
    {
        var order = await _shop.PlaceOkAsync(80_000, [(await _shop.AddBookAsync(stock: 1), 1)]);
        await _shop.ReportAsync(await _shop.SendAsync(order), "Delivered");
        var payment = Assert.Single(await _shop.GetAsync<List<OwedDeliveryCash>>("/api/delivery-cash")).PaymentId;
        Task<Reply> SettleAsync(string? note) =>
            _shop.PostAsync("/api/delivery-cash/settle", new { id = Guid.NewGuid(), paymentIds = new[] { payment }, received = 60_000, note });
        Assert.Contains("\"note\"", (await SettleAsync(null)).Body);
        Assert.Equal(HttpStatusCode.NoContent, (await SettleAsync("Fee")).Status);
        var settled = Assert.Single(await _shop.GetAsync<List<SettlementResponse>>("/api/delivery-cash/settlements"));
        Assert.Equal((1, 80_000m, 60_000m, "Fee"), (settled.Payments, settled.Expected, settled.Received, settled.Note));
        Assert.Equal(1, await _shop.CountAsync("audit_entries", "action = 'delivery_cash.settled'"));
        await _shop.CheckBooksAsync();
    }

    /// <summary>One visitor with invented phone numbers could hold the whole stock, so a shop can let such orders end.</summary>
    [Fact]
    public async Task Orders_without_payment_end_if_the_shop_wants_to_confirm_them_and_does_not()
    {
        var book = await _shop.AddBookAsync(stock: 5);
        var before = await _shop.PlaceOkAsync(80_000, [(book, 1)]);
        await _shop.SetAsync("web-hours-to-confirm", 2);
        var (joke, kept, sent) = (await _shop.PlaceOkAsync(80_000, [(book, 1)]), await _shop.PlaceOkAsync(80_000, [(book, 1)]),
            await _shop.PlaceOkAsync(80_000, [(book, 1)]));
        Assert.Equal(HttpStatusCode.OK, (await _shop.PostAsync($"/api/online-orders/{kept.Id}/keep", new { })).Status);
        await _shop.SendAsync(sent);
        _shop.Factory.Clock.Skip(TimeSpan.FromHours(3));
        await _shop.ExpireOrdersAsync();
        Assert.Equal(["Confirmed", "Cancelled", "Confirmed", "Confirmed"],
            await Task.WhenAll(new[] { before, joke, kept, sent }.Select(async o => (await _shop.GetOrderAsync(o)).Status)));
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task A_free_order_waits_for_no_money()
    {
        var order = await _shop.PlaceOkAsync(0, [(await _shop.AddBookAsync(price: 0, stock: 1), 1)], payment: "BankTransfer");
        Assert.Equal("Preparing", (await _shop.TrackAsync(order)).Stage);
        Assert.Null((await _shop.GetOrderAsync(order)).Online!.PayBefore);
    }

    [Fact]
    public async Task Visitors_learn_no_codes_of_the_shop()
    {
        var phone = await _shop.AddPhoneAsync(5_000_000, "IMEI-1", "IMEI-2");
        var order = await _shop.PlaceOkAsync(5_000_000, [(phone, 1)]);
        Assert.Null((await _shop.TrackAsync(order)).Lines[0].Serial);
        await _shop.ReportAsync(await _shop.SendAsync(order), "Delivered");
        Assert.StartsWith("IMEI-", (await _shop.TrackAsync(order)).Lines[0].Serial);

        var book = await _shop.AddBookAsync(stock: 3);
        var sku = await _shop.Database.QueryAsync<string>($"SELECT sku FROM variants WHERE id = '{book}'");
        var refused = await _shop.PlaceAsync(NewOrder(320_000, [(book, 4)]));
        Assert.True(refused.ErrorCode == "insufficient_stock" && !refused.Body.Contains(sku), refused.Body);
        Assert.Contains("\"total\":0", (await _shop.Factory.CreateBrowser().SendAsync(HttpMethod.Get, $"/api/web-shop/products?search={sku}")).Body);

        await _shop.Database.ExecuteAsync("UPDATE products SET is_online = false; UPDATE variants SET price = 77777");
        var cart = await _shop.Factory.CreateBrowser().SendAsync(HttpMethod.Post, "/api/web-shop/cart", new { lines = new[] { new { variantId = book, quantity = 1 } } });
        Assert.DoesNotContain("77777", cart.Body);
    }

    private Task<Reply> CancelAsync(WebOrder order) => _shop.PostAsync($"/api/online-orders/{order.Id}/cancel", new { reason = "Test" });

    private Task<List<OnlineOrderSummary>> OpenAsync() => _shop.GetAsync<List<OnlineOrderSummary>>("/api/online-orders?open=true");

    private async Task CountAsync(Guid variantId, params string[] serials)
    {
        var id = Guid.NewGuid();
        await _shop.PostAsync("/api/stock-counts", new { id, locationId = _shop.LocationId, variantIds = new[] { variantId } });
        await _shop.Owner.SendAsync(HttpMethod.Put, $"/api/stock-counts/{id}/lines", new { lines = new[] { new { variantId, serials } } });
        var posted = await _shop.PostAsync($"/api/stock-counts/{id}/post", new { });
        Assert.True(posted.Status == HttpStatusCode.OK, posted.Body);
    }
}
