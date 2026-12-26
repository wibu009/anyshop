using System.Net;
using AnyShop.Common.Application.Access;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Orders.Application.Orders.GetOrder;
using AnyShop.Modules.Orders.Application.Repairs;

namespace AnyShop.IntegrationTests.Orders;

/// <summary>Warranties (rule 7.11), and things of customers that the shop repairs (rules 7.12 and 7.13).</summary>
public sealed class RepairTests : IAsyncLifetime
{
    private const string Phone = "0912 345 678";
    private Shop _shop = null!;
    private Guid _phone;

    public async ValueTask InitializeAsync()
    {
        _shop = await Shop.StartAsync();
        await _shop.SetAsync("uses-repairs", true);
        _phone = await _shop.AddPhoneAsync(5_000_000, "IMEI-1", "IMEI-2");
        await SetWarrantyAsync(12);
    }

    public ValueTask DisposeAsync() => _shop.DisposeAsync();

    [Fact]
    public async Task A_phone_under_warranty_is_repaired_for_free()
    {
        var order = (await _shop.SellSerialAsync(_phone, "IMEI-1", 5_000_000)).Read<OrderResponse>();
        Assert.Equal(12, order.Lines[0].WarrantyMonths);
        // Later settings do not touch what was sold.
        await SetWarrantyAsync(0);
        foreach (var asked in new[] { "imei-1", order.Number.ToLowerInvariant() })
        {
            var sold = Assert.Single(await FindAsync(asked));
            Assert.Equal((Today().AddMonths(12), true, false, null), (sold.Until, sold.IsUnderWarranty, sold.HasComeBack, sold.RepairNumber));
        }

        Assert.Empty(await FindAsync("IMEI"));
        var (id, token) = (Guid.NewGuid(), NewToken());
        var body = Intake(id, token, order.Lines[0].Id, isFree: true);
        Assert.Equal(HttpStatusCode.NoContent, (await TakeInAsync(body)).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await TakeInAsync(body)).Status);
        Assert.Equal("request_id_reused", (await TakeInAsync(Intake(id, NewToken(), order.Lines[0].Id, isFree: true))).ErrorCode);
        Assert.Equal("repair_exists", (await TakeInAsync(Intake(Guid.NewGuid(), NewToken(), order.Lines[0].Id, isFree: true))).ErrorCode);
        Assert.StartsWith("R-", Assert.Single(await FindAsync("IMEI-1")).RepairNumber);

        // A screen from the shelf, at the cost of the shop. Two repairs cannot use the last one, and what an order holds stays.
        var screen = await _shop.AddBookAsync(price: 900_000, stock: 2, unitCost: 400_000);
        await _shop.OpenWebShopAsync(withBankAccount: false);
        await _shop.PlaceOkAsync(900_000, [(screen, 1)], "Pickup");
        var second = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.NoContent, (await TakeInAsync(Intake(second, NewToken(), null, isFree: false))).Status);
        var goods = new[] { new { variantId = screen, quantity = 1 } };
        var (one, other) = (Guid.NewGuid(), Guid.NewGuid());
        var replies = await _shop.Database.OverlapAsync($"SELECT 1 FROM variants WHERE id = '{screen}' FOR UPDATE",
            () => _shop.PostAsync($"/api/repairs/{id}/parts", new { id = one, goods }), () => _shop.PostAsync($"/api/repairs/{second}/parts", new { id = other, goods }));
        Assert.Equal([HttpStatusCode.NoContent, HttpStatusCode.Conflict], replies.Select(r => r.Status).Order());
        // The answer got lost, so the page sends it again.
        var (winner, used) = replies[0].Status == HttpStatusCode.NoContent ? (id, one) : (second, other);
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync($"/api/repairs/{winner}/parts", new { id = used, goods })).Status);
        Assert.Equal("request_id_reused", (await _shop.PostAsync($"/api/repairs/{winner}/parts", new { id = used, goods = new[] { new { variantId = screen, quantity = 2 } } })).ErrorCode);
        Assert.Equal("request_id_reused", (await _shop.PostAsync($"/api/repairs/{(winner == id ? second : id)}/parts", new { id = used, goods })).ErrorCode);
        Assert.Equal((1m, "Repair"), (await _shop.OnHandAsync(screen), await _shop.Database.QueryAsync<string>("SELECT reason FROM stock_write_offs")));

        Assert.Equal("repair_not_ready", (await CloseAsync(id, isRepaired: true)).ErrorCode);
        var step = new { id = Guid.NewGuid(), status = "Ready", note = "A new screen", isUnderWarranty = true };
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync($"/api/repairs/{id}/steps", step)).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync($"/api/repairs/{id}/steps", step)).Status);
        Assert.Equal("request_id_reused", (await _shop.PostAsync($"/api/repairs/{id}/steps", step with { note = "Another one" })).ErrorCode);
        Assert.Equal("request_id_reused", (await _shop.PostAsync($"/api/repairs/{second}/steps", step with { isUnderWarranty = false })).ErrorCode);
        // While the shop has it, nobody gets the money back for it.
        Assert.Equal("in_repair", (await _shop.ReturnAsync(Guid.NewGuid(), order)).ErrorCode);
        var tracked = await TrackAsync(token);
        Assert.Equal(("Ready", true, null, 2, "A new screen"), (tracked.Status, tracked.IsUnderWarranty, tracked.Estimate, tracked.Steps.Count, tracked.Steps[1].Note));
        Assert.Equal(HttpStatusCode.NoContent, (await CloseAsync(id, isRepaired: true)).Status);
        Assert.Equal("repair_closed", (await CloseAsync(id, isRepaired: true)).ErrorCode);
        var done = await _shop.GetAsync<RepairResponse>($"/api/repairs/{id}");
        Assert.Equal(("HandedOver", null, 1, order.Number), (done.Summary.Status, done.SaleId, winner == id ? done.Parts.Count : 1, done.OrderNumber));
        Assert.Equal(HttpStatusCode.Created, (await _shop.ReturnAsync(Guid.NewGuid(), order)).Status);
        await Assert.ThrowsAnyAsync<Exception>(() => _shop.Database.ExecuteAsync("DELETE FROM repairs"));
        await Assert.ThrowsAnyAsync<Exception>(() => _shop.Database.ExecuteAsync("UPDATE repair_parts SET quantity = 2"));
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task A_warranty_ends_and_goods_that_came_back_have_none()
    {
        var order = (await _shop.SellSerialAsync(_phone, "IMEI-1", 5_000_000)).Read<OrderResponse>();
        await _shop.ReturnAsync(Guid.NewGuid(), order);
        Assert.True(Assert.Single(await FindAsync("IMEI-1")).HasComeBack);
        Assert.Equal("came_back", (await TakeInAsync(Intake(Guid.NewGuid(), NewToken(), order.Lines[0].Id, isFree: true))).ErrorCode);

        order = (await _shop.SellSerialAsync(_phone, "IMEI-2", 5_000_000)).Read<OrderResponse>();
        var end = Today().AddMonths(12);
        await SkipToAsync(end);
        Assert.True(Assert.Single(await FindAsync("IMEI-2")).IsUnderWarranty);
        await SkipToAsync(end.AddDays(1));
        Assert.False(Assert.Single(await FindAsync("IMEI-2")).IsUnderWarranty);
        Assert.Equal("warranty_over", (await TakeInAsync(Intake(Guid.NewGuid(), NewToken(), order.Lines[0].Id, isFree: true))).ErrorCode);
        // The shop buys it back and sells it again. It belongs to somebody else now.
        Assert.Equal(HttpStatusCode.Created, (await _shop.ReceiveSerialsAsync(_phone, 1_000_000, "IMEI-2")).Status);
        Assert.True(Assert.Single(await FindAsync("IMEI-2")).HasComeBack);
        Assert.Equal("another_owner", (await TakeInAsync(Intake(Guid.NewGuid(), NewToken(), order.Lines[0].Id, isFree: false))).ErrorCode);
        order = (await _shop.SellSerialAsync(_phone, "IMEI-2", 5_000_000)).Read<OrderResponse>();
        Assert.Equal([false, true], (await FindAsync("IMEI-2")).Select(s => s.HasComeBack).Order());
        // For money, the shop still takes it.
        Assert.Equal(HttpStatusCode.NoContent, (await TakeInAsync(Intake(Guid.NewGuid(), NewToken(), order.Lines[0].Id, isFree: false))).Status);
    }

    [Fact]
    public async Task The_customer_agrees_and_pays_with_a_sale()
    {
        var work = await _shop.AddCoffeeAsync(200_000);
        var (id, token) = (Guid.NewGuid(), NewToken());
        Assert.Equal(HttpStatusCode.BadRequest, (await TakeInAsync(Intake(id, token, null, isFree: true))).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await TakeInAsync(Intake(id, token, null, isFree: false))).Status);
        Assert.Equal("nothing_to_answer", (await AnswerAsync(token, true)).ErrorCode);
        await StepAsync(id, "WaitingForCustomer", 150_000);
        await StepAsync(id, "WaitingForCustomer", 200_000);
        // The page of the customer still shows the first price.
        Assert.Equal("estimate_changed", (await AnswerAsync(token, true, 150_000)).ErrorCode);
        Assert.Equal((true, 200_000m), (await TrackAsync(token)) is var asked ? (asked.CanAnswer, asked.Estimate) : default);
        Assert.Equal(HttpStatusCode.NotFound, (await AnswerAsync(NewToken(), true)).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await AnswerAsync(token, true, 200_000)).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await AnswerAsync(token, true, 200_000)).Status);
        Assert.Equal("nothing_to_answer", (await AnswerAsync(token, false)).ErrorCode);

        // Two tills at the same moment: one sale, one repair, one hand-over.
        object Sale() => new { id = Guid.NewGuid(), locationId = _shop.LocationId, expectedTotal = 200_000, repairId = id, lines = new[] { new { variantId = work, quantity = 1 } } };
        Assert.Equal("repair_not_ready", (await _shop.PostAsync("/api/counter-sales", Sale())).ErrorCode);
        await StepAsync(id, "Ready", 200_000);
        Assert.Equal([null, 150_000m, 200_000m, 200_000m, 200_000m], (await TrackAsync(token)).Steps.Select(s => s.Estimate));
        Assert.Equal(HttpStatusCode.BadRequest, (await CloseAsync(id, isRepaired: true)).Status);
        var replies = await _shop.Database.OverlapAsync($"SELECT 1 FROM repairs WHERE id = '{id}' FOR UPDATE", () => _shop.PostAsync("/api/counter-sales", Sale()), () => _shop.PostAsync("/api/counter-sales", Sale()));
        Assert.Equal([HttpStatusCode.Created, HttpStatusCode.Conflict], replies.Select(r => r.Status).Order());
        Assert.Equal(1, await _shop.CountAsync("orders"));
        var done = await _shop.GetAsync<RepairResponse>($"/api/repairs/{id}");
        Assert.Equal(("HandedOver", true), (done.Summary.Status, done.SaleId is not null));
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task Only_who_may_sees_and_changes_repairs()
    {
        var (id, token) = (Guid.NewGuid(), NewToken());
        Assert.Equal(HttpStatusCode.NoContent, (await TakeInAsync(Intake(id, token, null, isFree: false))).Status);
        var (technician, elsewhere, packer) = (await _shop.AddStaffAsync([Permission.RepairGoods]), await _shop.AddStaffAsync([Permission.RepairGoods], locationId: await _shop.AddLocationAsync()), await _shop.AddStaffAsync([Permission.ManageOnlineOrders]));
        var seen = (await technician.Client.SendAsync(HttpMethod.Get, $"/api/repairs/{id}")).Read<RepairResponse>();
        Assert.True(seen.IsMasked);
        Assert.EndsWith("678", seen.Summary.Phone);
        Assert.DoesNotContain("912", seen.Summary.Phone);
        Assert.Equal(HttpStatusCode.NotFound, (await elsewhere.Client.SendAsync(HttpMethod.Get, $"/api/repairs/{id}")).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await elsewhere.Client.SendAsync(HttpMethod.Post, $"/api/repairs/{id}/close", new { id = Guid.NewGuid(), isRepaired = false })).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await packer.Client.SendAsync(HttpMethod.Get, "/api/repairs?open=true")).Status);

        // A new slip, and the old one is worth nothing.
        var next = NewToken();
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync($"/api/repairs/{id}/link", new { trackingToken = next })).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await _shop.PostAsync("/api/web-shop/repairs/track", new { token })).Status);
        var page = await _shop.Factory.CreateBrowser().SendAsync(HttpMethod.Post, "/api/web-shop/repairs/track", new { token = next });
        Assert.True(page.Status == HttpStatusCode.OK && !page.Body.Contains("Lan") && !page.Body.Contains("678"), page.Body);

        // Whoever wants to be forgotten gets the thing back first.
        var customer = Guid.NewGuid();
        Task<Reply> SaveAsync(string phone) => _shop.Owner.SendAsync(HttpMethod.Put, $"/api/customers/{customer}", new { name = "Lan", phone, creditLimit = 0 });
        var added = await SaveAsync(Phone);
        Assert.True(added.Status < HttpStatusCode.BadRequest, added.Body);
        var known = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.NoContent, (await TakeInAsync(Intake(known, NewToken(), null, isFree: false))).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await CloseAsync(id, isRepaired: false, "Lan wants it back")).Status);
        // The number changes, and the repair is still theirs.
        Assert.True((await SaveAsync("0900 000 111")).Status < HttpStatusCode.BadRequest);
        await _shop.Owner.ConfirmAsync();
        Assert.Equal("repair_open", (await _shop.PostAsync($"/api/customers/{customer}/remove", new { })).ErrorCode);
        Assert.Equal(HttpStatusCode.NoContent, (await CloseAsync(known, isRepaired: false, "Lan wants it back")).Status);
        Assert.True((await SaveAsync(Phone)).Status < HttpStatusCode.BadRequest);
        var removed = await _shop.PostAsync($"/api/customers/{customer}/remove", new { });
        Assert.True(removed.Status < HttpStatusCode.BadRequest, removed.Body);
        Assert.Equal(0, await _shop.CountAsync("repairs", "customer_name = 'Lan' OR phone <> '' OR phone_key <> '' OR fault <> ''") + await _shop.CountAsync("repair_steps", "note IS NOT NULL"));
        await _shop.CheckBooksAsync();
    }

    /// <summary>The number of a stranger is not enough to learn what they bought at other locations.</summary>
    [Fact]
    public async Task A_phone_number_shows_other_locations_only_under_warranty()
    {
        var customer = Guid.NewGuid();
        Assert.True((await _shop.Owner.SendAsync(HttpMethod.Put, $"/api/customers/{customer}", new { name = "Lan", phone = Phone })).Status < HttpStatusCode.BadRequest);
        var book = await _shop.AddBookAsync(stock: 1);
        var sold = await _shop.PostAsync("/api/counter-sales", new
        {
            id = Guid.NewGuid(), locationId = _shop.LocationId, expectedTotal = 5_080_000, customerId = customer, lines = new object[] { new { variantId = _phone, serial = "IMEI-1" }, new { variantId = book, quantity = 1 } },
        });
        Assert.True(sold.Status == HttpStatusCode.Created, sold.Body);
        var elsewhere = await _shop.AddStaffAsync([Permission.Sell], locationId: await _shop.AddLocationAsync());
        Assert.Equal(2, (await FindAsync("0912345678")).Count);
        Assert.Equal("IMEI-1", Assert.Single((await elsewhere.Client.SendAsync(HttpMethod.Get, "/api/warranties?text=0912345678")).Read<List<SoldThing>>()).Serial);
        var refunds = await _shop.AddStaffAsync([Permission.TakeReturns]);
        Assert.Equal(HttpStatusCode.Forbidden, (await refunds.Client.SendAsync(HttpMethod.Get, "/api/warranties?text=0912345678")).Status);
    }

    [Fact]
    public async Task Water_in_the_phone_ends_the_warranty_and_the_customer_decides()
    {
        var order = (await _shop.SellSerialAsync(_phone, "IMEI-1", 5_000_000)).Read<OrderResponse>();
        var (id, token) = (Guid.NewGuid(), NewToken());
        Assert.Equal(HttpStatusCode.NoContent, (await TakeInAsync(Intake(id, token, order.Lines[0].Id, isFree: true))).Status);
        Task<Reply> MoveAsync(bool isUnderWarranty, string? note) => _shop.PostAsync($"/api/repairs/{id}/steps", new { id = Guid.NewGuid(), status = "WaitingForCustomer", isUnderWarranty, note, estimate = 700_000 });
        Assert.Equal(HttpStatusCode.BadRequest, (await MoveAsync(false, null)).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await MoveAsync(false, "There is water in it")).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await MoveAsync(true, "It is dry again")).Status);
        Assert.Equal((false, 700_000m), (await TrackAsync(token)) is var asked ? (asked.IsUnderWarranty, asked.Estimate) : default);
        Assert.Equal(HttpStatusCode.NoContent, (await AnswerAsync(token, false)).Status);
        Assert.Equal("Declined", (await TrackAsync(token)).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await CloseAsync(id, isRepaired: false)).Status);
    }

    [Fact]
    public async Task Turning_repairs_off_keeps_what_is_still_here()
    {
        var id = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.NoContent, (await TakeInAsync(Intake(id, NewToken(), null, isFree: false))).Status);
        await _shop.SetAsync("uses-repairs", false);
        Assert.Equal("repairs_off", (await TakeInAsync(Intake(Guid.NewGuid(), NewToken(), null, isFree: false))).ErrorCode);
        Assert.Contains("\"hasRepairs\":true", (await _shop.Owner.SendAsync(HttpMethod.Get, "/api/shop")).Body);
        Assert.Equal(HttpStatusCode.NoContent, (await CloseAsync(id, isRepaired: false)).Status);
        Assert.Contains("\"hasRepairs\":false", (await _shop.Owner.SendAsync(HttpMethod.Get, "/api/shop")).Body);

        // A warranty is a promise, so it stays (rule 9.1).
        var order = (await _shop.SellSerialAsync(_phone, "IMEI-1", 5_000_000)).Read<OrderResponse>();
        Assert.Contains("\"hasRepairs\":true", (await _shop.Owner.SendAsync(HttpMethod.Get, "/api/shop")).Body);
        Assert.Equal("repairs_off", (await TakeInAsync(Intake(Guid.NewGuid(), NewToken(), order.Lines[0].Id, isFree: false))).ErrorCode);
        var garden = await _shop.AddLocationAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await TakeInAsync(Intake(Guid.NewGuid(), NewToken(), order.Lines[0].Id, isFree: true, garden))).Status);
        Assert.Contains("to repair", (await _shop.PostAsync($"/api/locations/{garden}/close", new { })).Body);
    }

    private static string NewToken() => Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)).Replace('+', '-').Replace('/', '_').TrimEnd('=');

    private object Intake(Guid id, string trackingToken, Guid? orderLineId, bool isFree, Guid? locationId = null) => new
    {
        id, locationId = locationId ?? _shop.LocationId, customerName = "Lan", phone = Phone, orderLineId, item = orderLineId is null ? "Laptop" : null, isUnderWarranty = isFree, fault = "Lan says that it does not start", trackingToken,
    };

    private Task<Reply> TakeInAsync(object body) => _shop.PostAsync("/api/repairs", body);

    private Task<Reply> CloseAsync(Guid id, bool isRepaired, string? reason = null) => _shop.PostAsync($"/api/repairs/{id}/close", new { id = Guid.NewGuid(), isRepaired, reason });

    private async Task StepAsync(Guid id, string status, decimal? estimate)
    {
        var reply = await _shop.PostAsync($"/api/repairs/{id}/steps", new { id = Guid.NewGuid(), status, estimate });
        Assert.True(reply.Status == HttpStatusCode.NoContent, reply.Body);
    }

    private Task<List<SoldThing>> FindAsync(string text) => _shop.GetAsync<List<SoldThing>>($"/api/warranties?text={Uri.EscapeDataString(text)}");

    private async Task<TrackedRepair> TrackAsync(string token) => (await _shop.PostAsync("/api/web-shop/repairs/track", new { token })).Read<TrackedRepair>();

    private Task<Reply> AnswerAsync(string token, bool agrees, decimal? estimate = null) => _shop.PostAsync("/api/web-shop/repairs/answer", new { token, agrees, estimate });

    private DateOnly Today() => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(_shop.Factory.Clock.GetUtcNow(), "Asia/Ho_Chi_Minh").DateTime);

    private async Task SkipToAsync(DateOnly day)
    {
        _shop.Factory.Clock.Skip(TimeSpan.FromDays(day.DayNumber - Today().DayNumber));
        await _shop.Owner.SignInAsync(ShopFactory.OwnerEmail, ShopFactory.OwnerPassword);
    }

    private async Task SetWarrantyAsync(int months)
    {
        var type = (await _shop.GetAsync<List<Modules.Catalog.Application.ProductTypes.ProductTypeResponse>>("/api/product-types")).Single(t => t.TrackingMode == "Serial");
        await _shop.Owner.PublishAsync(new Change("productTypes", type.Key, new { name = type.Name, trackingMode = "Serial", attributes = Array.Empty<object>(), warrantyMonths = months }));
    }
}
