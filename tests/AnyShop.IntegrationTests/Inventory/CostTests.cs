using System.Net;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Inventory.Application.Locations.GetLocations;
using AnyShop.Modules.Inventory.Domain.Stock;

namespace AnyShop.IntegrationTests.Inventory;

public sealed class CostTests(Shop shop) : IClassFixture<Shop>
{
    [Fact]
    public async Task Edge_case_8_later_price_and_cost_changes_do_not_touch_a_sale()
    {
        var book = await shop.AddBookAsync(stock: 10);
        var sold = await shop.SellOkAsync(book);
        Assert.Equal((80_000m, 50_000m, 30_000m), (sold.Lines[0].UnitPrice, sold.Lines[0].UnitCost, sold.Lines[0].Profit));

        await shop.ChangePriceAsync(book, 90_000);
        await shop.ReceiveAsync(book, 10, 60_000);

        var later = await shop.GetOrderAsync(sold.Id);
        Assert.Empty(later.Lines[0].Parts);
        Assert.Equal(sold.Lines[0] with { Parts = later.Lines[0].Parts }, later.Lines[0]);
        Assert.Equal(sold.Total, later.Total);
        Assert.Equal((90_000m, 55_263.157895m), await PriceAndCostAsync(book));

        // Goods come back at the cost they left with (rule 4.4): (19 x 55,263.157895 + 50,000) / 20.
        await shop.ReturnAsync(Guid.NewGuid(), sold);
        Assert.Equal((90_000m, 55_000m), await PriceAndCostAsync(book));
        Assert.Equal(20, await shop.OnHandAsync(book));
    }

    [Fact]
    public async Task Receipts_at_the_same_time_all_count_in_the_average()
    {
        var book = await shop.AddBookAsync();
        await shop.Database.ExecuteAsync(
            $"INSERT INTO locations (id, name) VALUES ('{Guid.NewGuid()}', 'Second shop') ON CONFLICT DO NOTHING");
        var locations = (await shop.GetAsync<List<LocationResponse>>("/api/locations")).Select(l => l.Id).ToList();

        var replies = await shop.Database.OverlapAsync($"SELECT 1 FROM variants WHERE id = '{book}' FOR UPDATE",
            [.. Enumerable.Range(1, 8).Select(i => (Func<Task<Reply>>)(
                () => shop.ReceiveAsync(book, 1, i * 10_000, locationId: locations[i % 2])))]);

        Assert.All(replies, r => Assert.Equal(HttpStatusCode.Created, r.Status));
        Assert.Equal(8, await shop.OnHandAsync(book));
        Assert.Equal(45_000m, Math.Round((await shop.GetVariantAsync(book)).AverageCost!.Value, 2));
    }

    [Fact]
    public async Task A_receipt_sent_twice_is_saved_once()
    {
        var book = await shop.AddBookAsync();
        var id = Guid.NewGuid();

        var replies = await shop.Database.OverlapAsync($"SELECT 1 FROM variants WHERE id = '{book}' FOR UPDATE",
            () => shop.ReceiveAsync(book, 10, 50_000, id),
            () => shop.ReceiveAsync(book, 10, 50_000, id));
        var different = await shop.ReceiveAsync(book, 11, 50_000, id);

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Created], replies.Select(r => r.Status).Order());
        Assert.Equal("request_id_reused", different.ErrorCode);
        Assert.Equal(10, await shop.OnHandAsync(book));
    }

    [Theory]
    [InlineData(0, 70_000, 5, 40_000, 40_000)]
    [InlineData(-2, 70_000, 5, 40_000, 40_000)]
    [InlineData(10, 50_000, 10, 60_000, 55_000)]
    [InlineData(1, 1, 2, 2, 1.666667)]
    public void Moving_average(double onHand, double average, double quantity, double unitCost, double expected) =>
        Assert.Equal((decimal)expected, MovingAverage.After((decimal)onHand, (decimal)average, (decimal)quantity, (decimal)unitCost));

    private async Task<(decimal Price, decimal Cost)> PriceAndCostAsync(Guid book)
    {
        var variant = await shop.GetVariantAsync(book);
        return (variant.Price, variant.AverageCost!.Value);
    }
}
