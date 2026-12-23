using AnyShop.IntegrationTests.Abstractions;
using Npgsql;

namespace AnyShop.IntegrationTests.Inventory;

public sealed class LedgerTests(Shop shop) : IClassFixture<Shop>
{
    [Fact]
    public async Task Stock_levels_can_be_rebuilt_from_the_ledger()
    {
        var first = await shop.AddBookAsync(stock: 10);
        var second = await shop.AddBookAsync(stock: 7);
        var order = await shop.SellOkAsync(first, quantity: 3, total: 240_000);
        await shop.SellOkAsync(second);
        await shop.ReturnAsync(Guid.NewGuid(), order);
        await shop.SellAsync(Guid.NewGuid(), 8_000_000, (second, 100));

        const string Snapshot =
            "SELECT string_agg(concat_ws(' ', variant_id, location_id, on_hand), E'\\n' ORDER BY variant_id, location_id) FROM stock_levels";
        var before = await shop.Database.QueryAsync<string>(Snapshot);
        await shop.Database.ExecuteAsync(
            """
            TRUNCATE stock_levels;
            INSERT INTO stock_levels (variant_id, location_id, on_hand)
            SELECT variant_id, location_id, sum(quantity) FROM stock_movements GROUP BY variant_id, location_id;
            """);

        Assert.Equal(before, await shop.Database.QueryAsync<string>(Snapshot));
        Assert.Equal((10m, 6m), (await shop.OnHandAsync(first), await shop.OnHandAsync(second)));
    }

    [Theory]
    [InlineData("stock_movements")]
    [InlineData("payments")]
    [InlineData("refunds")]
    [InlineData("order_lines")]
    [InlineData("returns")]
    [InlineData("return_lines")]
    [InlineData("goods_receipts")]
    [InlineData("goods_receipt_lines")]
    [InlineData("cash_movements")]
    [InlineData("stock_write_offs")]
    [InlineData("stock_write_off_lines")]
    public async Task Finished_records_cannot_be_changed_or_deleted(string table)
    {
        var order = await shop.SellOkAsync(await shop.AddBookAsync(stock: 1));
        await shop.ReturnAsync(Guid.NewGuid(), order);
        await shop.PostAsync("/api/cash-movements", new { id = Guid.NewGuid(), cashShiftId = shop.ShiftId, kind = "Added", amount = 1, reason = "Test" });
        await shop.PostAsync("/api/stock-write-offs", new
        {
            id = Guid.NewGuid(), locationId = shop.LocationId, reason = "Damaged", lines = new[] { new { order.Lines[0].VariantId, quantity = 1 } },
        });

        foreach (var sql in new[] { $"UPDATE {table} SET id = id", $"DELETE FROM {table}", $"TRUNCATE {table} CASCADE" })
        {
            var error = await Assert.ThrowsAsync<PostgresException>(() => shop.Database.ExecuteAsync(sql));
            Assert.Contains("not allowed", error.MessageText);
        }
    }

    [Fact]
    public async Task Orders_cannot_be_deleted()
    {
        await shop.SellOkAsync(await shop.AddBookAsync(stock: 1));
        await Assert.ThrowsAsync<PostgresException>(() => shop.Database.ExecuteAsync("DELETE FROM orders"));
    }
}
