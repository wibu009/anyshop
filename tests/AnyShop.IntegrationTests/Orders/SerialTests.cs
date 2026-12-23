using System.Net;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Inventory.Application.Units;
using AnyShop.Modules.Orders.Application.CounterSales.ScanCode;
using AnyShop.Modules.Orders.Application.Orders.GetOrder;

namespace AnyShop.IntegrationTests.Orders;

public sealed class SerialTests(Shop shop) : IClassFixture<Shop>
{
    [Fact]
    public async Task A_piece_is_sold_at_its_own_cost_and_only_that_piece_can_come_back()
    {
        var phone = await shop.AddPhoneAsync(5_000_000, "A-1");
        await shop.ReceiveSerialsAsync(phone, 4_000_000, " a-2 ");

        var order = (await shop.SellSerialAsync(phone, "A-2", 5_000_000)).Read<OrderResponse>();

        Assert.Equal(("A-2", 4_000_000m, 1_000_000m), (order.Lines[0].Serial, order.Lines[0].UnitCost, order.Lines[0].Profit));
        Assert.Equal((1m, "Sold", "InStock"), (await shop.OnHandAsync(phone), await StatusAsync(phone, "A-2"), await StatusAsync(phone, "A-1")));
        Assert.Equal("serial_not_in_stock", (await shop.SellSerialAsync(phone, "A-2", 5_000_000)).ErrorCode);

        Assert.Equal(HttpStatusCode.Created, (await shop.ReturnPartAsync(order, 1, condition: "Damaged")).Status);
        Assert.Equal(("Damaged", 1m), (await StatusAsync(phone, "A-2"), await shop.OnHandAsync(phone)));
        Assert.Equal("serial_not_in_stock", (await shop.SellSerialAsync(phone, "A-2", 5_000_000)).ErrorCode);
    }

    [Fact]
    public async Task Two_sales_of_the_same_piece_at_once_only_one_succeeds()
    {
        var phone = await shop.AddPhoneAsync(5_000_000, "B-1", "B-2");
        var replies = await shop.Database.OverlapAsync($"SELECT 1 FROM variants WHERE id = '{phone}' FOR UPDATE",
            () => shop.SellSerialAsync(phone, "B-1", 5_000_000), () => shop.SellSerialAsync(phone, "B-1", 5_000_000));

        Assert.Single(replies, r => r.Status == HttpStatusCode.Created);
        Assert.Single(replies, r => r.ErrorCode == "serial_not_in_stock");
        Assert.Equal(1, await shop.OnHandAsync(phone));
    }

    /// <summary>Rule 7.5. The shop bought the phone back and sold it to someone else, so the first order has no claim on it.</summary>
    [Fact]
    public async Task A_piece_that_was_bought_back_and_sold_again_belongs_only_to_the_new_order()
    {
        var phone = await shop.AddPhoneAsync(5_000_000, "C-1");
        var first = (await shop.SellSerialAsync(phone, "C-1", 5_000_000)).Read<OrderResponse>();
        Assert.Equal(HttpStatusCode.Created, (await shop.ReceiveSerialsAsync(phone, 2_000_000, "C-1")).Status);
        Assert.Equal("serial_not_sold", (await shop.ReturnPartAsync(first, 1)).ErrorCode);
        var second = (await shop.SellSerialAsync(phone, "C-1", 5_000_000)).Read<OrderResponse>();
        Assert.Equal(2_000_000, second.Lines[0].UnitCost);

        Assert.Equal("serial_not_sold", (await shop.ReturnPartAsync(first, 1)).ErrorCode);
        Assert.Equal(HttpStatusCode.Created, (await shop.ReturnPartAsync(second, 1)).Status);
        Assert.Equal(1, await shop.OnHandAsync(phone));
    }

    [Fact]
    public async Task A_used_piece_can_have_its_own_price()
    {
        var phone = await shop.AddPhoneAsync(5_000_000, "D-1", "D-2");
        var unit = (await UnitsAsync(phone)).Single(u => u.Serial == "D-1");
        await shop.Owner.SendAsync(HttpMethod.Put, $"/api/stock-units/{unit.Id}/price", new { price = 3_500_000 });
        var described = await shop.Owner.SendAsync(HttpMethod.Put, $"/api/stock-units/{unit.Id}/note", new { note = " Small scratch " });
        Assert.Equal((3_500_000m, "Small scratch"), (described.Read<UnitResponse>().Price, described.Read<UnitResponse>().Note));

        var scan = await shop.GetAsync<ScanResponse>($"/api/counter-sales/scan?code=d-1&locationId={shop.LocationId}");
        Assert.Equal(("D-1", 3_500_000m, false), (scan.Serial, scan.Price, scan.NeedsSerial));
        Assert.Equal("total_changed", (await shop.SellSerialAsync(phone, "D-1", 5_000_000)).ErrorCode);
        Assert.Equal(HttpStatusCode.Created, (await shop.SellSerialAsync(phone, "D-1", 3_500_000)).Status);
        Assert.Equal(HttpStatusCode.Created, (await shop.SellSerialAsync(phone, "D-2", 5_000_000)).Status);
    }

    /// <summary>Whichever is first, nothing breaks: the sale charges the price it saw, or notices that it changed.</summary>
    [Fact]
    public async Task Changing_the_price_of_a_piece_while_it_is_sold_is_safe()
    {
        var phone = await shop.AddPhoneAsync(5_000_000, "F-1");
        var unit = (await UnitsAsync(phone)).Single();
        var replies = await shop.Database.OverlapAsync($"SELECT 1 FROM variants WHERE id = '{phone}' FOR UPDATE",
            () => shop.SellSerialAsync(phone, "F-1", 5_000_000),
            () => shop.Owner.SendAsync(HttpMethod.Put, $"/api/stock-units/{unit.Id}/price", new { price = 4_000_000 }));

        Assert.True(replies[0].Status == HttpStatusCode.Created || replies[0].ErrorCode == "total_changed", replies[0].Body);
        Assert.Equal(HttpStatusCode.OK, replies[1].Status);
        Assert.Equal(4_000_000, (await UnitsAsync(phone)).Single().Price);
    }

    [Fact]
    public async Task Serial_numbers_are_required_exactly_where_they_belong()
    {
        var (phone, book) = (await shop.AddPhoneAsync(5_000_000, "E-1"), await shop.AddBookAsync(stock: 1));

        Assert.Equal(HttpStatusCode.BadRequest, (await shop.ReceiveAsync(phone, 2, 1_000)).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await shop.ReceiveSerialsAsync(book, 1_000, "X")).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await shop.ReceiveSerialsAsync(phone, 1_000, "E-2", "e-2")).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await shop.ReceiveSerialsAsync(phone, 1_000, " ")).Status);
        Assert.Equal("serial_exists", (await shop.ReceiveSerialsAsync(phone, 1_000, "E-2", "E-1")).ErrorCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await shop.SellAsync(Guid.NewGuid(), 5_000_000, (phone, 1))).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await shop.SellSerialAsync(book, "E-1", 80_000)).Status);
        Assert.Equal((1m, 1m), (await shop.OnHandAsync(phone), await shop.OnHandAsync(book)));
    }

    private Task<List<UnitResponse>> UnitsAsync(Guid variantId) => shop.GetAsync<List<UnitResponse>>($"/api/stock-units?variantId={variantId}");

    private async Task<string> StatusAsync(Guid variantId, string serial) => (await UnitsAsync(variantId)).Single(u => u.Serial == serial).Status;
}
