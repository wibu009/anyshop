using System.Net;
using AnyShop.Common.Application;
using AnyShop.Common.Application.Access;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Accounting.Application.Books;
using AnyShop.Modules.Inventory.Application.Locations.GetLocations;
using AnyShop.Modules.Inventory.Application.Reports.GetStockReport;
using AnyShop.Modules.Inventory.Application.Stock.GetStockLevels;
using AnyShop.Modules.Inventory.Application.Transfers.GetTransfers;
using AnyShop.Modules.Orders.Application.Orders.GetOrder;
using AnyShop.Modules.Orders.Application.Reports.GetSalesReport;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.IntegrationTests.Inventory;

/// <summary>Rule 3.7 and everything else that a shop with several locations needs.</summary>
public sealed class TransferTests : IAsyncLifetime
{
    private readonly Guid _second = Guid.NewGuid();
    private Shop _shop = null!;

    public async ValueTask InitializeAsync()
    {
        _shop = await Shop.StartAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await SaveAsync(_second, "Second shop", "2 Side Street")).Status);
    }

    public ValueTask DisposeAsync() => _shop.DisposeAsync();

    [Fact]
    public async Task Goods_on_their_way_belong_to_nobody_and_everything_still_adds_up()
    {
        var book = await _shop.AddBookAsync(stock: 10);
        var phone = await _shop.AddPhoneAsync(5_000_000, "IMEI-1", "IMEI-2");
        var before = await _shop.GetAsync<StockReport>("/api/reports/stock");
        var id = Guid.NewGuid();
        var lines = new object[] { new { variantId = book, quantity = 5 }, new { variantId = phone, serial = "imei-1" } };
        var replies = await _shop.Database.OverlapAsync($"SELECT 1 FROM variants WHERE id = '{book}' FOR UPDATE", () => SendAsync(id, lines), () => SendAsync(id, lines));
        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Created], replies.Select(r => r.Status).Order());
        Assert.Equal("request_id_reused", (await SendAsync(id, [new { variantId = book, quantity = 4 }])).ErrorCode);

        // Neither here nor there, but still a part of what the shop owns.
        Assert.Equal((5m, 0m), (await LevelAsync(book, _shop.LocationId), await LevelAsync(book, _second)));
        Assert.Equal("insufficient_stock", (await _shop.SellAsync(Guid.NewGuid(), 480_000, (book, 6))).ErrorCode);
        Assert.Equal(HttpStatusCode.Conflict, (await _shop.SellSerialAsync(phone, "IMEI-1", 5_000_000)).Status);
        Assert.Equal(before.Value, (await _shop.GetAsync<StockReport>("/api/reports/stock")).Value);
        await _shop.ReceiveAsync(book, 10, 80_000);
        Assert.Equal(65_000, (await _shop.GetVariantAsync(book)).AverageCost);
        await _shop.CheckBooksAsync();

        // One book got lost. Two people say so at the same moment, and later somebody says something else.
        var transfer = Assert.Single(await OpenAsync());
        Assert.Equal(("Second shop", 2, true), (transfer.To, transfer.Lines.Count, transfer.CanReceive));
        var bookLine = transfer.Lines.Single(l => l.Serial is null).Id;
        Assert.Equal(HttpStatusCode.BadRequest, (await ReceiveAsync(id, (bookLine, 6))).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await ReceiveAsync(id, (Guid.NewGuid(), 1))).Status);
        var received = await _shop.Database.OverlapAsync($"SELECT 1 FROM variants WHERE id = '{book}' FOR UPDATE", () => ReceiveAsync(id, (bookLine, 4)), () => ReceiveAsync(id, (bookLine, 4)));
        Assert.All(received, r => Assert.True(r.Status == HttpStatusCode.NoContent, r.Body));
        Assert.Equal("transfer_received", (await ReceiveAsync(id)).ErrorCode);
        Assert.Empty(await OpenAsync());
        Assert.Equal((15m, 4m, 1m), (await LevelAsync(book, _shop.LocationId), await LevelAsync(book, _second), await LevelAsync(phone, _second)));
        Assert.Equal(1, await _shop.CountAsync("stock_units", "serial = 'IMEI-1' AND status = 'InStock' AND location_id = '" + _second + "'"));

        // The books only know the loss, not the way between two locations of the shop.
        var goods = (await _shop.GetAsync<BooksResponse>("/api/books?pack=international")).Sheets.Single(s => s.Title == "Stock by product");
        Assert.Equal((await _shop.GetAsync<StockReport>("/api/reports/stock")).Value, goods.Totals[^1].Number);
        Assert.Equal(8, await _shop.CountAsync("stock_movements", "reason = 'Transfer'"));
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task Goods_that_nobody_wants_come_back()
    {
        var phone = await _shop.AddPhoneAsync(5_000_000, "A", "B");
        var id = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.Created, (await SendAsync(id, [new { variantId = phone, serial = "A" }, new { variantId = phone, serial = "B" }])).Status);
        var line = Assert.Single(await OpenAsync()).Lines.Single(l => l.Serial == "B");
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync($"/api/stock-transfers/{id}/receive", new { cameBack = true, arrived = new[] { new { lineId = line.Id, quantity = 0 } } })).Status);
        Assert.Equal((1m, 0m), (await LevelAsync(phone, _shop.LocationId), await LevelAsync(phone, _second)));
        Assert.Equal(HttpStatusCode.Created, (await _shop.SellSerialAsync(phone, "A", 5_000_000)).Status);
        Assert.Equal(1, await _shop.CountAsync("stock_units", "serial = 'B' AND status = 'Lost'"));
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task People_send_from_where_they_work_and_receive_where_they_work()
    {
        var book = await _shop.AddBookAsync(stock: 10);
        var here = (await _shop.AddStaffAsync([Permission.MoveStock])).Client;
        var there = (await _shop.AddStaffAsync([Permission.MoveStock], locationId: _second)).Client;
        var other = (await _shop.AddStaffAsync([Permission.AdjustStock])).Client;
        var id = Guid.NewGuid();
        object[] lines = [new { variantId = book, quantity = 2 }];
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(id, lines, client: other)).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(id, lines, client: there)).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(id, lines, to: _shop.LocationId, client: here)).Status);
        Assert.Contains((await here.SendAsync(HttpMethod.Get, "/api/stock-transfers/places")).Read<List<PlaceResponse>>(), p => p.Id == _second);
        Assert.Equal(HttpStatusCode.Created, (await SendAsync(id, lines, client: here)).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await here.SendAsync(HttpMethod.Post, $"/api/stock-transfers/{id}/receive", new { })).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await there.SendAsync(HttpMethod.Post, $"/api/stock-transfers/{id}/receive", new { cameBack = true })).Status);
        var seen = (await there.SendAsync(HttpMethod.Get, "/api/stock-transfers?open=true")).Read<List<TransferResponse>>().Single();
        Assert.Equal((true, false), (seen.CanReceive, seen.CanTakeBack));
        Assert.Equal(HttpStatusCode.NoContent, (await there.SendAsync(HttpMethod.Post, $"/api/stock-transfers/{id}/receive", new { })).Status);
        Assert.Equal(2, await LevelAsync(book, _second));

        // Nobody works in between.
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(Guid.NewGuid(), lines, to: new Guid("00000000-0000-0000-0000-000000000001"))).Status);
        Assert.DoesNotContain(await _shop.GetAsync<List<LocationResponse>>("/api/locations"), l => l.Name.Contains("way", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_location_only_closes_when_nothing_is_open_there()
    {
        var book = await _shop.AddBookAsync(stock: 5);
        var transfer = Guid.NewGuid();
        await SendAsync(transfer, [new { variantId = book, quantity = 5 }]);
        Assert.Contains("on their way", (await CloseAsync(_second)).Body);
        await ReceiveAsync(transfer);
        Assert.Contains("still goods", (await CloseAsync(_second)).Body);
        Assert.Contains("web shop", (await CloseAsync(_shop.LocationId)).Body);
        var back = Guid.NewGuid();
        await SendAsync(back, [new { variantId = book, quantity = 5 }], from: _second, to: _shop.LocationId);
        await ReceiveAsync(back);

        // Somebody opens a cash shift at the moment when the owner closes the location: only one of them wins.
        var shift = Guid.NewGuid();
        var replies = await _shop.Database.OverlapAsync($"SELECT 1 FROM locations WHERE id = '{_second}' FOR UPDATE",
            () => CloseAsync(_second), () => _shop.PostAsync("/api/cash-shifts", new { id = shift, locationId = _second, openingFloat = 0 }));
        Assert.Contains(replies, r => r.Status == HttpStatusCode.Conflict);
        if (replies[0].Status != HttpStatusCode.NoContent)
        {
            Assert.Contains("cash shift", replies[0].Body);
            await _shop.PostAsync($"/api/cash-shifts/{shift}/close", new { countedCash = 0 });
            Assert.Equal(HttpStatusCode.NoContent, (await CloseAsync(_second)).Status);
        }

        Assert.True((await _shop.GetAsync<List<LocationResponse>>("/api/locations")).Single(l => l.Id == _second).IsClosed);
        Assert.Equal("location_closed", (await SendAsync(Guid.NewGuid(), [new { variantId = book, quantity = 1 }])).ErrorCode);
        Assert.Equal("location_closed", (await _shop.ReceiveAsync(book, 1, 1, locationId: _second)).ErrorCode);
        Assert.Equal("location_closed", (await _shop.PostAsync($"/api/locations/{_second}/sell-online", new { })).ErrorCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync($"/api/locations/{_second}/open", new { })).Status);
        Assert.Equal(HttpStatusCode.Created, (await _shop.ReceiveAsync(book, 1, 1, locationId: _second)).Status);
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task A_new_name_stays_after_the_next_start()
    {
        var main = await _shop.GetAsync<List<LocationResponse>>("/api/locations");
        var old = main.Single(l => l.Id == _shop.LocationId).Name;
        Assert.Equal(HttpStatusCode.BadRequest, (await RenameAsync("Second shop")).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await RenameAsync("Old town")).Status);
        await using (var scope = _shop.Factory.Services.CreateAsyncScope())
        {
            foreach (var task in scope.ServiceProvider.GetServices<IStartupTask>())
            {
                await task.RunAsync(CancellationToken.None);
            }
        }

        Assert.Equal(["Old town", "Second shop"], (await _shop.GetAsync<List<LocationResponse>>("/api/locations")).Select(l => l.Name));
        Assert.NotEqual("Old town", old);
        // Repeating a lost answer adds nothing, and another name for the same ID is refused.
        Assert.Equal(HttpStatusCode.NoContent, (await SaveAsync(_second, "Second shop", "2 Side Street")).Status);
        Assert.Equal("request_id_reused", (await SaveAsync(_second, "Third shop", null)).ErrorCode);
        var staff = (await _shop.AddStaffAsync([Permission.PrepareConfiguration, Permission.MoveStock])).Client;
        Assert.Equal(HttpStatusCode.Forbidden, (await staff.SendAsync(HttpMethod.Post, "/api/locations", new { id = Guid.NewGuid(), name = "Mine" })).Status);

        Task<Reply> RenameAsync(string name) => _shop.Owner.SendAsync(HttpMethod.Put, $"/api/locations/{_shop.LocationId}", new { name });
    }

    /// <summary>Customers bring goods to the shop that is near.</summary>
    [Fact]
    public async Task Goods_come_back_at_another_location()
    {
        var book = await _shop.AddBookAsync(stock: 5);
        var (order, swapped) = (await _shop.SellOkAsync(book), await _shop.SellOkAsync(book));
        var shift = Guid.NewGuid();
        await _shop.PostAsync("/api/cash-shifts", new { id = shift, locationId = _second, openingFloat = 100_000 });
        object[] returned = [new { orderLineId = order.Lines[0].Id, quantity = 1, condition = "Resellable" }];
        var back = await _shop.PostAsync("/api/returns", new { id = Guid.NewGuid(), orderId = order.Id, locationId = _second, lines = returned });
        Assert.True(back.Status == HttpStatusCode.Created, back.Body);
        Assert.Equal((1m, 20_000m, 1_160_000m), (await LevelAsync(book, _second), (await _shop.GetShiftAsync(shift)).Cash.Expected, (await _shop.GetShiftAsync()).Cash.Expected));

        var exchange = await _shop.PostAsync("/api/exchanges", new
        {
            id = Guid.NewGuid(), orderId = swapped.Id, locationId = _second, expectedDifference = 0, lines = new[] { new { variantId = book, quantity = 1 } },
            returnedLines = new[] { new { orderLineId = swapped.Lines[0].Id, quantity = 1, condition = "Damaged" } },
        });
        Assert.True(exchange.Status == HttpStatusCode.Created, exchange.Body);
        // The reports of a location show what happened to its goods and its money.
        Assert.Equal((0m, 160_000m), (await ReturnedAsync(_shop.LocationId), await ReturnedAsync(_second)));
        Assert.Equal((_second, 0m, 3m), (exchange.Read<OrderResponse>().LocationId, await LevelAsync(book, _second), await LevelAsync(book, _shop.LocationId)));
        await _shop.CheckBooksAsync();
    }

    /// <summary>Goods that somebody counts before receiving them would count twice.</summary>
    [Fact]
    public async Task Counting_does_not_receive_goods()
    {
        var book = await _shop.AddBookAsync(stock: 10);
        var id = Guid.NewGuid();
        await SendAsync(id, [new { variantId = book, quantity = 5 }]);
        await _shop.ReceiveAsync(book, 1, 50_000, locationId: _second);
        var count = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.OK, (await _shop.PostAsync("/api/stock-counts", new { id = count, locationId = _second, variantIds = new[] { book } })).Status);
        await CountAsync(6);
        Assert.Equal("transfer_open", (await PostAsync()).ErrorCode);
        await ReceiveAsync(id);
        await CountAsync(6);
        Assert.Equal(HttpStatusCode.OK, (await PostAsync()).Status);
        Assert.Equal((5m, 6m), (await LevelAsync(book, _shop.LocationId), await LevelAsync(book, _second)));
        await _shop.CheckBooksAsync();

        Task<Reply> CountAsync(int counted) => _shop.Owner.SendAsync(HttpMethod.Put, $"/api/stock-counts/{count}/lines", new { lines = new[] { new { variantId = book, counted } } });
        Task<Reply> PostAsync() => _shop.PostAsync($"/api/stock-counts/{count}/post", new { });
    }

    [Fact]
    public async Task Choosing_the_location_of_the_web_shop_while_goods_leave_is_no_deadlock()
    {
        var book = await _shop.AddBookAsync(stock: 50);
        for (var round = 0; round < 10; round++)
        {
            var (from, to) = round % 2 == 0 ? (_shop.LocationId, _second) : (_second, _shop.LocationId);
            var replies = await Task.WhenAll(SellOnlineAsync(to), SendAsync(Guid.NewGuid(), [new { variantId = book, quantity = 1 }]), SellOnlineAsync(from), SendAsync(Guid.NewGuid(), [new { variantId = book, quantity = 1 }]));
            Assert.All(replies, r => Assert.True(r.Status is HttpStatusCode.NoContent or HttpStatusCode.Created, r.Body));
        }

        Task<Reply> SellOnlineAsync(Guid id) => _shop.PostAsync($"/api/locations/{id}/sell-online", new { });
    }

    /// <summary>Only somebody at the other location, or a person who may write goods off, can say that something is missing.</summary>
    [Fact]
    public async Task Nobody_writes_goods_off_by_sending_them_to_themselves()
    {
        var book = await _shop.AddBookAsync(stock: 10);
        var clerk = (await _shop.AddStaffAsync([Permission.MoveStock])).Client;
        var id = Guid.NewGuid();
        await SendAsync(id, [new { variantId = book, quantity = 10 }], client: clerk);
        var line = Assert.Single(await OpenAsync()).Lines[0].Id;
        Assert.Equal(HttpStatusCode.Forbidden, (await BackAsync(clerk, 0)).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await BackAsync(clerk, 10)).Status);
        Assert.Equal(10, await LevelAsync(book, _shop.LocationId));

        Task<Reply> BackAsync(HttpClient client, int quantity) =>
            client.SendAsync(HttpMethod.Post, $"/api/stock-transfers/{id}/receive", new { cameBack = true, arrived = new[] { new { lineId = line, quantity } } });
    }

    private Task<Reply> SaveAsync(Guid id, string name, string? address) => _shop.PostAsync("/api/locations", new { id, name, address });

    private async Task<decimal> ReturnedAsync(Guid locationId) => (await _shop.GetAsync<SalesReport>($"/api/reports/sales?locationId={locationId}")).Total.Returned;

    private Task<Reply> CloseAsync(Guid id) => _shop.PostAsync($"/api/locations/{id}/close", new { });

    private Task<Reply> SendAsync(Guid id, object[] lines, Guid? from = null, Guid? to = null, HttpClient? client = null) =>
        (client ?? _shop.Owner).SendAsync(HttpMethod.Post, "/api/stock-transfers", new { id, fromId = from ?? _shop.LocationId, toId = to ?? _second, lines });

    private Task<Reply> ReceiveAsync(Guid id, params (Guid LineId, decimal Quantity)[] arrived) =>
        _shop.PostAsync($"/api/stock-transfers/{id}/receive", new { arrived = arrived.Select(a => new { a.LineId, a.Quantity }) });

    private Task<List<TransferResponse>> OpenAsync() => _shop.GetAsync<List<TransferResponse>>("/api/stock-transfers?open=true");

    private async Task<decimal> LevelAsync(Guid variantId, Guid locationId) =>
        (await _shop.GetAsync<List<StockLevelResponse>>("/api/stock-levels")).SingleOrDefault(l => l.VariantId == variantId && l.LocationId == locationId)?.OnHand ?? 0;
}
