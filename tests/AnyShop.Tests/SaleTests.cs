using System.Net;
using AnyShop.Modules.Inventory;
using AnyShop.Modules.Orders;
using AnyShop.Tests.Support;

namespace AnyShop.Tests;

/// <summary>Edge cases 1 to 5 in docs/BUSINESS_RULES.md.</summary>
public sealed class SaleTests(Shop shop) : IClassFixture<Shop>
{
    private static string LockVariant(Guid id) => $"SELECT 1 FROM variants WHERE id = '{id}' FOR UPDATE";

    [Fact]
    public async Task Sale_saves_order_payment_and_movement()
    {
        var book = await shop.AddBookAsync(stock: 10);

        var order = await shop.SellOkAsync(book, quantity: 2, total: 160_000);

        Assert.Equal(("Completed", "Paid", "Fulfilled"), (order.Status, order.PaymentStatus, order.FulfillmentStatus));
        Assert.Equal(160_000, order.Total);
        Assert.Equal(160_000, Assert.Single(order.Payments).Amount);
        Assert.Equal(8, await shop.OnHandAsync(book));
        var movements = await shop.GetAsync<List<MovementResponse>>($"/api/stock-movements?variantId={book}");
        Assert.Equal([(-2m, "Sale", order.Id), (10m, "Receipt", movements[1].SourceId)],
            movements.Select(m => (m.Quantity, m.Reason, m.SourceId)));
    }

    [Fact]
    public async Task Edge_case_1_two_sales_compete_for_the_last_item()
    {
        var book = await shop.AddBookAsync(stock: 1);

        var replies = await shop.Database.OverlapAsync(LockVariant(book),
            () => shop.SellAsync(Guid.NewGuid(), 80_000, (book, 1)),
            () => shop.SellAsync(Guid.NewGuid(), 80_000, (book, 1)));

        Assert.Equal([HttpStatusCode.Created, HttpStatusCode.Conflict], replies.Select(r => r.Status).Order());
        Assert.Equal("insufficient_stock", replies.Single(r => r.Status == HttpStatusCode.Conflict).ErrorCode);
        Assert.Equal(0, await shop.OnHandAsync(book));
        Assert.Equal(1, await shop.CountAsync("order_lines", $"variant_id = '{book}'"));
    }

    [Fact]
    public async Task Edge_case_1_many_sales_never_oversell()
    {
        var book = await shop.AddBookAsync(stock: 5);

        var replies = await shop.Database.OverlapAsync(LockVariant(book),
            [.. Enumerable.Range(0, 20).Select(_ => (Func<Task<Reply>>)(() => shop.SellAsync(Guid.NewGuid(), 80_000, (book, 1))))]);

        Assert.Equal(5, replies.Count(r => r.Status == HttpStatusCode.Created));
        Assert.Equal(15, replies.Count(r => r.ErrorCode == "insufficient_stock"));
        Assert.Equal(0, await shop.OnHandAsync(book));
    }

    [Fact]
    public async Task Edge_case_2_orders_with_the_same_variants_in_opposite_order_do_not_deadlock()
    {
        const int Rounds = 25;
        var first = await shop.AddBookAsync(stock: 100);
        var second = await shop.AddBookAsync(stock: 100);

        for (var round = 0; round < Rounds; round++)
        {
            var replies = await Task.WhenAll(
                shop.SellAsync(Guid.NewGuid(), 160_000, (first, 1), (second, 1)),
                shop.SellAsync(Guid.NewGuid(), 160_000, (second, 1), (first, 1)),
                shop.SellAsync(Guid.NewGuid(), 160_000, (first, 1), (second, 1)),
                shop.SellAsync(Guid.NewGuid(), 160_000, (second, 1), (first, 1)));
            Assert.All(replies, r => Assert.True(r.Status == HttpStatusCode.Created, r.Body));
        }

        Assert.Equal(0, await shop.OnHandAsync(first));
        Assert.Equal(0, await shop.OnHandAsync(second));
    }

    [Fact]
    public async Task Edge_case_3_an_order_sent_several_times_at_once_is_saved_once()
    {
        var book = await shop.AddBookAsync(stock: 10);
        var id = Guid.NewGuid();

        var replies = await shop.Database.OverlapAsync(LockVariant(book),
            [.. Enumerable.Range(0, 5).Select(_ => (Func<Task<Reply>>)(() => shop.SellAsync(id, 80_000, (book, 1))))]);

        Assert.Equal(1, replies.Count(r => r.Status == HttpStatusCode.Created));
        Assert.Equal(4, replies.Count(r => r.Status == HttpStatusCode.OK));
        Assert.Single(replies.Select(r => r.Body).Distinct());
        await AssertSoldOnceAsync(id, book);
    }

    [Fact]
    public async Task Edge_case_3_an_order_sent_again_later_returns_the_first_result()
    {
        var book = await shop.AddBookAsync(stock: 1);
        var id = Guid.NewGuid();
        var first = await shop.SellAsync(id, 80_000, (book, 1));
        await shop.ChangePriceAsync(book, 90_000);

        var again = await shop.SellAsync(id, 80_000, (book, 1.0m));

        Assert.Equal((HttpStatusCode.Created, HttpStatusCode.OK), (first.Status, again.Status));
        Assert.Equal(first.Body, again.Body);
        await AssertSoldOnceAsync(id, book);
    }

    [Fact]
    public async Task Edge_case_4_the_same_order_id_with_different_content_is_rejected()
    {
        var book = await shop.AddBookAsync(stock: 10);
        var id = Guid.NewGuid();

        var replies = await shop.Database.OverlapAsync(LockVariant(book),
            () => shop.SellAsync(id, 80_000, (book, 1)),
            () => shop.SellAsync(id, 160_000, (book, 2)));
        var later = await shop.SellAsync(id, 240_000, (book, 3));

        Assert.Single(replies, r => r.Status == HttpStatusCode.Created);
        Assert.Single(replies, r => r.ErrorCode == "request_id_reused");
        Assert.Equal((HttpStatusCode.Conflict, "request_id_reused"), (later.Status, later.ErrorCode));
        Assert.Equal(1, await shop.CountAsync("orders", $"id = '{id}'"));
        Assert.Equal(1, await shop.CountAsync("payments", $"order_id = '{id}'"));
    }

    [Theory]
    [InlineData("orders", "INSERT")]
    [InlineData("order_lines", "INSERT")]
    [InlineData("stock_levels", "UPDATE")]
    [InlineData("stock_movements", "INSERT")]
    [InlineData("payments", "INSERT")]
    [InlineData("orders", "UPDATE")]
    [InlineData("payments", "INSERT", true)]
    public async Task Edge_case_5_a_sale_that_fails_at_any_step_saves_nothing(string table, string operation, bool atCommit = false)
    {
        await using var own = await StartShopAsync();
        var book = await own.Shop.AddBookAsync(stock: 10);
        var id = Guid.NewGuid();
        await own.Shop.Database.ExecuteAsync(
            $"""
            CREATE FUNCTION break_it() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'broken on purpose'; END $$;
            CREATE {(atCommit ? "CONSTRAINT" : "")} TRIGGER break_it AFTER {operation} ON {table}
            {(atCommit ? "DEFERRABLE INITIALLY DEFERRED" : "")} FOR EACH ROW EXECUTE FUNCTION break_it();
            """);

        var broken = await own.Shop.SellAsync(id, 80_000, (book, 1));

        Assert.Equal(HttpStatusCode.InternalServerError, broken.Status);
        Assert.DoesNotContain("broken on purpose", broken.Body);
        foreach (var name in new[] { "orders", "order_lines", "payments" })
        {
            Assert.Equal(0, await own.Shop.CountAsync(name));
        }

        Assert.Equal(1, await own.Shop.CountAsync("stock_movements"));
        Assert.Equal(10, await own.Shop.OnHandAsync(book));

        // The same request succeeds once the problem is gone.
        await own.Shop.Database.ExecuteAsync("DROP FUNCTION break_it() CASCADE");
        Assert.Equal(HttpStatusCode.Created, (await own.Shop.SellAsync(id, 80_000, (book, 1))).Status);
    }

    [Fact]
    public async Task A_sale_with_one_product_out_of_stock_saves_nothing()
    {
        var available = await shop.AddBookAsync(stock: 10);
        var missing = await shop.AddBookAsync();
        var id = Guid.NewGuid();

        var reply = await shop.SellAsync(id, 160_000, (available, 1), (missing, 1));

        Assert.Equal((HttpStatusCode.Conflict, "insufficient_stock"), (reply.Status, reply.ErrorCode));
        Assert.Equal(0, await shop.CountAsync("orders", $"id = '{id}'"));
        Assert.Equal(10, await shop.OnHandAsync(available));
    }

    [Fact]
    public async Task The_servers_price_wins_when_it_changed_after_the_customer_saw_it()
    {
        var book = await shop.AddBookAsync(stock: 10);
        await shop.ChangePriceAsync(book, 90_000);

        var reply = await shop.SellAsync(Guid.NewGuid(), 80_000, (book, 1));

        Assert.Equal((HttpStatusCode.Conflict, "total_changed"), (reply.Status, reply.ErrorCode));
        Assert.Equal(10, await shop.OnHandAsync(book));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("1.5")]
    [InlineData("1000001")]
    public async Task Impossible_quantities_are_rejected(string quantity)
    {
        var book = await shop.AddBookAsync(stock: 10);
        var value = decimal.Parse(quantity, System.Globalization.CultureInfo.InvariantCulture);

        var sale = await shop.SellAsync(Guid.NewGuid(), value * 80_000, (book, value));
        var receipt = await shop.ReceiveAsync(book, value, 50_000);

        Assert.Equal((HttpStatusCode.BadRequest, HttpStatusCode.BadRequest), (sale.Status, receipt.Status));
        Assert.Equal(10, await shop.OnHandAsync(book));
    }

    private async Task AssertSoldOnceAsync(Guid orderId, Guid book)
    {
        Assert.Equal(1, await shop.CountAsync("orders", $"id = '{orderId}'"));
        Assert.Equal(1, await shop.CountAsync("payments", $"order_id = '{orderId}'"));
        Assert.Equal(1, await shop.CountAsync("stock_movements", $"source_id = '{orderId}' AND variant_id = '{book}'"));
    }

    private static async Task<OwnShop> StartShopAsync()
    {
        var own = new Shop();
        await own.InitializeAsync();
        return new OwnShop(own);
    }

    private sealed record OwnShop(Shop Shop) : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => Shop.DisposeAsync();
    }
}
