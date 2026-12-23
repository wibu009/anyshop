using System.Net;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Orders.Application.Online.QuoteCart;
using static AnyShop.IntegrationTests.Abstractions.WebShopClient;

namespace AnyShop.IntegrationTests.Online;

/// <summary>The web shop and the counter sell from the same stock (rules 3.1, 3.4 and 5.3 to 5.5).</summary>
public sealed class OnlineStockTests(OnlineStockTests.OpenShop fixture) : IClassFixture<OnlineStockTests.OpenShop>
{
    private readonly Shop _shop = fixture.Shop;

    public sealed class OpenShop : IAsyncLifetime
    {
        public Shop Shop { get; private set; } = null!;

        public async ValueTask InitializeAsync()
        {
            Shop = await Shop.StartAsync();
            await Shop.OpenWebShopAsync();
        }

        public ValueTask DisposeAsync() => Shop.DisposeAsync();
    }

    [Fact]
    public async Task An_order_holds_its_goods_until_they_leave()
    {
        var book = await _shop.AddBookAsync(stock: 3);
        var order = await _shop.PlaceOkAsync(160_000, [(book, 2)]);
        Assert.Equal((3, 2), await _shop.StockOfAsync(book));
        Assert.Equal("insufficient_stock", (await _shop.SellAsync(Guid.NewGuid(), 160_000, (book, 2))).ErrorCode);
        Assert.Equal("insufficient_stock", (await _shop.PlaceAsync(NewOrder(160_000, [(book, 2)]))).ErrorCode);
        await _shop.SellOkAsync(book);

        await _shop.SendAsync(order);
        Assert.Equal((0, 0), await _shop.StockOfAsync(book));
        Assert.Equal(1, await _shop.CountAsync("stock_movements", $"source_id = '{order.Id}' AND quantity = -2"));
        await CheckBooksAsync();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task The_last_piece_goes_to_the_counter_or_to_the_web_shop_and_never_to_both(bool isSerial)
    {
        var serial = $"LAST-{Guid.NewGuid():N}".ToUpperInvariant();
        var (variant, price) = isSerial ? (await _shop.AddPhoneAsync(5_000_000, serial), 5_000_000m) : (await _shop.AddBookAsync(stock: 1), 80_000m);
        var replies = await _shop.Database.OverlapAsync($"SELECT 1 FROM variants WHERE id = '{variant}' FOR UPDATE",
            () => isSerial ? _shop.SellSerialAsync(variant, serial, price) : _shop.SellAsync(Guid.NewGuid(), price, (variant, 1)),
            () => _shop.PlaceAsync(NewOrder(price, [(variant, 1)])),
            () => _shop.PlaceAsync(NewOrder(price, [(variant, 1)])));
        Assert.Single(replies, r => r.Status == HttpStatusCode.Created);
        var (onHand, reserved) = await _shop.StockOfAsync(variant);
        Assert.Equal(0, onHand - reserved);
        await CheckBooksAsync();
    }

    [Fact]
    public async Task Orders_with_the_same_products_in_another_order_do_not_block_each_other()
    {
        var (a, b) = (await _shop.AddBookAsync(stock: 20), await _shop.AddBookAsync(stock: 20));
        var tasks = Enumerable.Range(0, 16).Select(i => Task.Run(() => i % 4 == 0
            ? _shop.SellAsync(Guid.NewGuid(), 160_000, (b, 1), (a, 1))
            : _shop.PlaceAsync(NewOrder(160_000, i % 2 == 0 ? [(a, 1), (b, 1)] : [(b, 1), (a, 1)]))));
        Assert.All(await Task.WhenAll(tasks), r => Assert.Equal(HttpStatusCode.Created, r.Status));
        Assert.Equal((16, 12), await _shop.StockOfAsync(a));
    }

    [Fact]
    public async Task A_reserved_piece_is_not_sold_to_someone_else()
    {
        var serials = new[] { $"R1-{Guid.NewGuid():N}".ToUpperInvariant(), $"R2-{Guid.NewGuid():N}".ToUpperInvariant() };
        var phone = await _shop.AddPhoneAsync(5_000_000, serials);
        var order = await _shop.PlaceOkAsync(5_000_000, [(phone, 1)]);
        var line = Assert.Single((await _shop.GetOrderAsync(order)).Lines);
        Assert.Equal(3_000_000, line.UnitCost);
        var (first, second) = (line.Serial!, serials.Single(s => s != line.Serial));

        Assert.Equal("serial_reserved", (await _shop.SellSerialAsync(phone, first, 5_000_000)).ErrorCode);
        Assert.Equal(HttpStatusCode.Created, (await _shop.SellSerialAsync(phone, second, 5_000_000)).Status);
        Assert.Equal("serial_exists", (await _shop.ReceiveSerialsAsync(phone, 1, first)).ErrorCode);
        Assert.Equal("insufficient_stock", (await _shop.PlaceAsync(NewOrder(5_000_000, [(phone, 1)]))).ErrorCode);

        await _shop.PostAsync($"/api/online-orders/{order.Id}/cancel", new { reason = "Changed mind" });
        Assert.Equal(HttpStatusCode.Created, (await _shop.SellSerialAsync(phone, first, 5_000_000)).Status);
        await CheckBooksAsync();
    }

    [Fact]
    public async Task A_piece_with_a_price_of_its_own_is_only_sold_at_the_counter()
    {
        var phone = await _shop.AddPhoneAsync(5_000_000);
        await _shop.PostAsync("/api/goods-receipts", new
        {
            id = Guid.NewGuid(), locationId = _shop.LocationId,
            lines = new[] { new { variantId = phone, serials = new[] { $"USED-{Guid.NewGuid():N}" }, unitCost = 1_000_000, price = 2_000_000 } },
        });
        Assert.Equal("insufficient_stock", (await _shop.PlaceAsync(NewOrder(5_000_000, [(phone, 1)]))).ErrorCode);
        Assert.Contains("sold out", Assert.Single((await CartAsync((phone, 1))).Problems));
    }

    [Fact]
    public async Task Goods_that_break_while_an_order_holds_them_leave_the_books_correct()
    {
        var book = await _shop.AddBookAsync(stock: 1);
        var order = await _shop.PlaceOkAsync(80_000, [(book, 1)]);
        var writeOff = await _shop.PostAsync("/api/stock-write-offs", new
        {
            id = Guid.NewGuid(), locationId = _shop.LocationId, reason = "Damaged", lines = new[] { new { variantId = book, quantity = 1 } },
        });
        Assert.Equal(HttpStatusCode.Created, writeOff.Status);
        var sent = await _shop.PostAsync("/api/shipments", new { id = Guid.NewGuid(), orderId = order.Id, carrier = "Fast Post" });
        Assert.Equal("insufficient_stock", sent.ErrorCode);
        Assert.Equal("Confirmed", (await _shop.GetOrderAsync(order)).Status);
        await _shop.PostAsync($"/api/online-orders/{order.Id}/cancel", new { reason = "Broken" });
        Assert.Equal((0, 0), await _shop.StockOfAsync(book));
        await CheckBooksAsync();
    }

    [Fact]
    public async Task A_count_treats_reserved_goods_as_goods_in_the_shop()
    {
        var serial = $"COUNT-{Guid.NewGuid():N}".ToUpperInvariant();
        var (book, phone) = (await _shop.AddBookAsync(stock: 4), await _shop.AddPhoneAsync(5_000_000, serial));
        var order = await _shop.PlaceOkAsync(5_080_000, [(book, 1), (phone, 1)]);
        var countId = Guid.NewGuid();
        await _shop.PostAsync("/api/stock-counts", new { id = countId, locationId = _shop.LocationId, variantIds = new[] { book, phone } });
        await _shop.Owner.SendAsync(HttpMethod.Put, $"/api/stock-counts/{countId}/lines", new
        {
            lines = new object[] { new { variantId = book, quantity = 4 }, new { variantId = phone, serials = new[] { serial } } },
        });
        var posted = await _shop.PostAsync($"/api/stock-counts/{countId}/post", new { });
        Assert.True(posted.Status == HttpStatusCode.OK, posted.Body);
        Assert.Equal((4, 1), await _shop.StockOfAsync(book));
        await _shop.SendAsync(order);
        await CheckBooksAsync();
    }

    [Fact]
    public async Task The_cart_tells_the_price_the_fee_and_what_does_not_work()
    {
        var (book, rare) = (await _shop.AddBookAsync(stock: 50), await _shop.AddBookAsync(price: 10_000, stock: 1));
        var cart = await CartAsync((book, 2), (rare, 3));
        Assert.Equal((190_000m, 190_000m), (cart.GoodsTotal, cart.Total));
        Assert.Contains("at most 1", Assert.Single(cart.Problems));
        // The stock is a business secret, so nobody sees more than they can order.
        Assert.Equal([10, 1], cart.Lines.Select(l => l.Available));
        Assert.Equal("too_many_pieces", (await _shop.PlaceAsync(NewOrder(880_000, [(book, 11)]))).ErrorCode);
    }

    private async Task<CartResponse> CartAsync(params (Guid VariantId, decimal Quantity)[] lines)
    {
        var reply = await _shop.Factory.CreateBrowser().SendAsync(
            HttpMethod.Post, "/api/web-shop/cart", new { lines = lines.Select(l => new { l.VariantId, l.Quantity }), delivery = "Delivery" });
        Assert.True(reply.Status == HttpStatusCode.OK, reply.Body);
        return reply.Read<CartResponse>();
    }

    private Task CheckBooksAsync() => _shop.CheckBooksAsync();
}
