using System.Net;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Catalog.Application.Products;
using AnyShop.Modules.Inventory.Application.Counts;
using AnyShop.Modules.Inventory.Application.Counts.GetCounts;
using AnyShop.Modules.Inventory.Application.Units;
using AnyShop.Modules.Orders.Application.Orders.GetOrder;

namespace AnyShop.IntegrationTests.Inventory;

/// <summary>Rule 3.6: a count posts the difference and keeps what happened while people were counting.</summary>
public sealed class CountTests(Shop shop) : IClassFixture<Shop>
{
    [Fact]
    public async Task A_count_keeps_the_sales_and_receipts_made_while_counting()
    {
        var (book, uncounted) = (await shop.AddBookAsync(stock: 10), await shop.AddBookAsync(stock: 4));
        var count = await StartAsync(book, uncounted);
        Assert.Equal(10, count.Lines.Single(l => l.VariantId == book).Expected);
        await shop.SellOkAsync(book, quantity: 2, total: 160_000);
        await shop.ReceiveAsync(book, 5, 50_000);

        // 10 - 2 + 5 is 13, but only 12 are on the shelf now. What happens after that is not part of the number.
        await EnterAsync(count, new { variantId = book, counted = 12 });
        await shop.SellOkAsync(book, quantity: 3, total: 240_000);
        await shop.ReceiveAsync(book, 1, 50_000);
        var posted = await PostAsync(count);

        Assert.Equal((HttpStatusCode.OK, "Posted"), (posted.Status, posted.Read<CountResponse>().Status));
        Assert.Equal([-1m, null], [.. new[] { book, uncounted }.Select(id => posted.Read<CountResponse>().Lines.Single(l => l.VariantId == id).Difference)]);
        Assert.Equal((10m, 4m, 50_000m), (await shop.OnHandAsync(book), await shop.OnHandAsync(uncounted), (await shop.GetVariantAsync(book)).AverageCost));

        Assert.Equal(HttpStatusCode.OK, (await PostAsync(count)).Status);
        Assert.Equal(10, await shop.OnHandAsync(book));
        Assert.Equal("count_closed", (await EnterAsync(count, new { variantId = book, counted = 1 })).ErrorCode);
        Assert.Equal("count_closed", (await shop.PostAsync($"/api/stock-counts/{count.Id}/cancel", new { })).ErrorCode);
    }

    [Fact]
    public async Task Posting_a_count_twice_at_once_changes_stock_once()
    {
        var book = await shop.AddBookAsync(stock: 10);
        var count = await StartAsync(book);
        await EnterAsync(count, new { variantId = book, counted = 13 });

        var replies = await shop.Database.OverlapAsync($"SELECT 1 FROM stock_counts WHERE id = '{count.Id}' FOR UPDATE",
            () => PostAsync(count), () => PostAsync(count));

        Assert.All(replies, r => Assert.Equal(HttpStatusCode.OK, r.Status));
        Assert.Equal(13, await shop.OnHandAsync(book));
    }

    [Fact]
    public async Task A_count_that_would_make_stock_negative_is_refused()
    {
        var book = await shop.AddBookAsync(stock: 5);
        var count = await StartAsync(book);
        await EnterAsync(count, new { variantId = book, counted = 0 });
        await shop.SellOkAsync(book, quantity: 4, total: 320_000);

        Assert.Equal("count_impossible", (await PostAsync(count)).ErrorCode);
        Assert.Equal(1, await shop.OnHandAsync(book));
    }

    [Fact]
    public async Task Pieces_with_serial_numbers_are_lost_and_found_one_by_one()
    {
        var phone = await shop.AddPhoneAsync(5_000_000, "S-1", "S-2", "S-3");
        var count = await StartAsync(phone);
        Assert.Equal(["S-1", "S-2", "S-3"], count.Lines[0].ExpectedSerials);
        // S-2 is sold before the shelf is counted, so it is not lost. S-3 really is.
        var sold = (await shop.SellSerialAsync(phone, "S-2", 5_000_000)).Read<OrderResponse>();
        await shop.ReceiveSerialsAsync(phone, 3_000_000, "S-4");
        await EnterAsync(count, new { variantId = phone, serials = new[] { "s-1", "S-4" } });
        // It comes back after the count. The count did not see it, but it is there.
        await shop.ReturnPartAsync(sold, 1);
        sold = (await shop.SellSerialAsync(phone, "S-2", 5_000_000)).Read<OrderResponse>();
        Assert.Equal(-1, (await PostAsync(count)).Read<CountResponse>().Lines[0].Difference);
        Assert.Equal("InStock Sold Lost InStock", await StatusesAsync(phone));
        Assert.Equal(2, await shop.OnHandAsync(phone));

        var next = await StartAsync(phone);
        Assert.Equal(["S-1", "S-4"], next.Lines[0].ExpectedSerials);
        await EnterAsync(next, new { variantId = phone, serials = new[] { "S-1", "S-3", "S-4", "S-9" } });
        Assert.Equal("serial_unknown", (await PostAsync(next)).ErrorCode);
        await EnterAsync(next, new { variantId = phone, serials = new[] { "S-1", "S-3", "S-4" } });
        Assert.Equal(1, (await PostAsync(next)).Read<CountResponse>().Lines[0].Difference);
        Assert.Equal(("InStock Sold InStock InStock", 3m), (await StatusesAsync(phone), await shop.OnHandAsync(phone)));
        Assert.Equal(HttpStatusCode.Created, (await shop.ReturnPartAsync(sold, 1)).Status);
    }

    [Fact]
    public async Task A_piece_that_comes_back_or_is_sold_after_the_count_keeps_its_state()
    {
        var phone = await shop.AddPhoneAsync(5_000_000, "R-1", "R-2", "R-3");
        var count = await StartAsync(phone);
        var sold = (await shop.SellSerialAsync(phone, "R-1", 5_000_000)).Read<OrderResponse>();
        await EnterAsync(count, new { variantId = phone, serials = new[] { "R-2", "R-3" } });
        await shop.ReturnPartAsync(sold, 1);
        await shop.SellSerialAsync(phone, "R-2", 5_000_000);

        Assert.Equal(0, (await PostAsync(count)).Read<CountResponse>().Lines[0].Difference);
        Assert.Equal(("InStock Sold InStock", 2m), (await StatusesAsync(phone), await shop.OnHandAsync(phone)));
    }

    /// <summary>Two counts of the same shelf would both take the missing goods away.</summary>
    [Fact]
    public async Task A_location_has_one_open_count_even_when_two_people_start_at_once()
    {
        await CloseOpenCountAsync();
        var book = await shop.AddBookAsync(stock: 10);
        var replies = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => shop.PostAsync(
            "/api/stock-counts", new { id = Guid.NewGuid(), locationId = shop.LocationId, variantIds = new[] { book } })));
        Assert.Single(replies, r => r.Status == HttpStatusCode.OK);
        Assert.Equal(3, replies.Count(r => r.ErrorCode == "count_open"));
    }

    /// <summary>Otherwise the shop would have stock without a single piece that can be sold.</summary>
    [Theory]
    [InlineData("tablet", "Serial")]
    [InlineData("juice", "None")]
    public async Task A_count_from_before_the_product_was_counted_in_another_way_is_refused(string key, string mode)
    {
        object Type(string counted) => new { name = key, trackingMode = counted, attributes = Array.Empty<object>() };
        var type = await shop.AddTypeAsync(key, Type("Quantity"));
        var tablet = (await shop.PostAsync("/api/products", new { productTypeId = type.Id, name = "T", sku = key, price = 1 })).Read<ProductResponse>().Variants[0].Id;
        var count = await StartAsync(tablet);
        await EnterAsync(count, new { variantId = tablet, counted = 3 });
        await shop.AddTypeAsync(key, Type(mode));

        Assert.Equal("tracking_changed", (await PostAsync(count)).ErrorCode);
        Assert.Equal(0, await shop.OnHandAsync(tablet));
    }

    [Fact]
    public async Task Broken_entries_are_refused_and_a_cancelled_count_changes_nothing()
    {
        var (book, phone, other) = (await shop.AddBookAsync(stock: 3), await shop.AddPhoneAsync(1, "T-1"), await shop.AddBookAsync(stock: 1));
        var count = await StartAsync(book, phone);

        foreach (var line in new object[]
        {
            new { variantId = book, counted = -1 }, new { variantId = book, counted = 1.5 }, new { variantId = other, counted = 1 },
            new { variantId = phone, counted = 1 }, new { variantId = phone, serials = new[] { " " } }, new { variantId = book, counted = 1, serials = new[] { "X" } },
        })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await EnterAsync(count, line)).Status);
        }

        await EnterAsync(count, new { variantId = book, counted = 0 });
        Assert.Null((await EnterAsync(count, new { variantId = book })).Read<CountResponse>().Lines.Single(l => l.VariantId == book).Counted);
        Assert.Equal("Cancelled", (await shop.PostAsync($"/api/stock-counts/{count.Id}/cancel", new { })).Read<CountResponse>().Status);
        Assert.Equal("count_closed", (await PostAsync(count)).ErrorCode);
        Assert.Equal(3, await shop.OnHandAsync(book));
    }

    [Fact]
    public async Task Damaged_and_lost_goods_leave_the_stock_once()
    {
        var (book, phone) = (await shop.AddBookAsync(stock: 5), await shop.AddPhoneAsync(1, "U-1", "U-2"));
        var id = Guid.NewGuid();
        Task<Reply> WriteOffAsync(Guid requestId, string reason, params object[] lines) =>
            shop.PostAsync("/api/stock-write-offs", new { id = requestId, locationId = shop.LocationId, reason, note = "Water", lines });

        Assert.Equal(HttpStatusCode.Created, (await WriteOffAsync(id, "Damaged", new { variantId = book, quantity = 2 }, new { variantId = phone, serial = "u-1" })).Status);
        Assert.Equal(HttpStatusCode.OK, (await WriteOffAsync(id, "Damaged", new { variantId = book, quantity = 2 }, new { variantId = phone, serial = "U-1" })).Status);
        Assert.Equal("request_id_reused", (await WriteOffAsync(id, "Lost", new { variantId = book, quantity = 2 })).ErrorCode);
        Assert.Equal("insufficient_stock", (await WriteOffAsync(Guid.NewGuid(), "Lost", new { variantId = book, quantity = 4 })).ErrorCode);
        Assert.Equal("serial_not_in_stock", (await WriteOffAsync(Guid.NewGuid(), "Lost", new { variantId = phone, serial = "U-1" })).ErrorCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await WriteOffAsync(Guid.NewGuid(), "Lost", new { variantId = phone, quantity = 1 })).Status);
        Assert.Equal((3m, 1m, "Damaged InStock"), (await shop.OnHandAsync(book), await shop.OnHandAsync(phone), await StatusesAsync(phone)));
    }

    private async Task<string> StatusesAsync(Guid variantId) => string.Join(' ',
        (await shop.GetAsync<List<UnitResponse>>($"/api/stock-units?variantId={variantId}")).OrderBy(u => u.Serial).Select(u => u.Status));

    /// <summary>A location has one open count, and the tests of this class share a location.</summary>
    private async Task CloseOpenCountAsync()
    {
        foreach (var open in (await shop.GetAsync<List<CountSummaryResponse>>("/api/stock-counts")).Where(c => c.Status == "Open"))
        {
            await shop.PostAsync($"/api/stock-counts/{open.Id}/cancel", new { });
        }
    }

    private async Task<CountResponse> StartAsync(params Guid[] variantIds)
    {
        await CloseOpenCountAsync();
        var reply = await shop.PostAsync("/api/stock-counts", new { id = Guid.NewGuid(), locationId = shop.LocationId, variantIds });
        Assert.True(reply.Status == HttpStatusCode.OK, reply.Body);
        return reply.Read<CountResponse>();
    }

    private Task<Reply> EnterAsync(CountResponse count, params object[] lines) =>
        shop.Owner.SendAsync(HttpMethod.Put, $"/api/stock-counts/{count.Id}/lines", new { lines });

    private Task<Reply> PostAsync(CountResponse count) => shop.PostAsync($"/api/stock-counts/{count.Id}/post", new { });
}
