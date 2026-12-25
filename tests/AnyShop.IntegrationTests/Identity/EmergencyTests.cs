using System.Net;
using System.Text.Json.Nodes;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Outbox;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Identity.Application.Auditing.GetAuditLog;
using AnyShop.Modules.Identity.Application.Security;
using AnyShop.Modules.Identity.Application.Staff.GetAccountWork;
using AnyShop.Modules.Identity.Application.Users;
using AnyShop.Modules.Identity.Domain.Security;
using AnyShop.Modules.Orders.Application.Orders.GetOrder;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.IntegrationTests.Identity;

/// <summary>What the owner does after a break-in: stop, look, repair, go on.</summary>
public sealed class EmergencyTests : IAsyncLifetime
{
    private readonly SoftwareAuthenticator _phone = new();
    private Shop _shop = null!;

    public async ValueTask InitializeAsync() => _shop = await Shop.StartAsync();

    public ValueTask DisposeAsync() => _shop.DisposeAsync();

    [Fact]
    public async Task Stopping_throws_everybody_out_and_only_selling_goes_on()
    {
        var staff = await _shop.AddStaffAsync([Permission.Sell, Permission.TakeReturns, Permission.ManageProducts, Permission.ManageCash], 100);
        var book = await _shop.AddBookAsync(stock: 10);
        var order = await _shop.SellOkAsync(book);
        var thief = await _shop.Factory.SignInAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await staff.Client.SendAsync(HttpMethod.Post, "/api/security/stop")).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.Owner.SendAsync(HttpMethod.Post, "/api/security/stop")).Status);

        // Only the browser that stopped it stays.
        Assert.Equal(HttpStatusCode.Unauthorized, (await thief.SendAsync(HttpMethod.Get, "/api/products")).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await staff.Client.SendAsync(HttpMethod.Get, "/api/products")).Status);
        Assert.NotNull((await _shop.GetAsync<UserResponse>("/api/auth/me")).StoppedAt);

        await staff.Client.SignInAsync(staff.Account.Email, staff.Password);
        var sale = await staff.Client.SendAsync(HttpMethod.Post, "/api/counter-sales", Sale(book));
        Assert.True(sale.Status == HttpStatusCode.Created, sale.Body);
        foreach (var client in new[] { staff.Client, _shop.Owner })
        {
            foreach (var attempt in new[]
            {
                await client.SendAsync(HttpMethod.Post, "/api/returns", Return(order)),
                await client.SendAsync(HttpMethod.Post, "/api/cash-movements", new { id = Guid.NewGuid(), cashShiftId = _shop.ShiftId, kind = "Removed", amount = 1, reason = "Theft" }),
            })
            {
                Assert.True(attempt.Status == HttpStatusCode.Conflict && attempt.ErrorCode == "shop_stopped", $"{attempt.Status} {attempt.Body}");
            }
        }

        // Change for the customers can go in. A thief cannot change prices, and the owner can put them right after a confirmation.
        Assert.Equal(HttpStatusCode.Created, (await staff.Client.SendAsync(HttpMethod.Post, "/api/cash-movements",
            new { id = Guid.NewGuid(), cashShiftId = _shop.ShiftId, kind = "Added", amount = 1_000, reason = "Change" })).Status);
        Assert.Equal("shop_stopped", (await staff.Client.SendAsync(HttpMethod.Put, $"/api/variants/{book}/price", new { price = 1 })).ErrorCode);
        _shop.Factory.Clock.Skip(Confirmation.Lifetime);
        Assert.Equal("confirmation_needed", (await _shop.Owner.SendAsync(HttpMethod.Put, $"/api/variants/{book}/price", new { price = 90_000 })).ErrorCode);
        await _shop.Owner.ConfirmAsync();
        Assert.Equal(HttpStatusCode.OK, (await _shop.Owner.SendAsync(HttpMethod.Put, $"/api/variants/{book}/price", new { price = 90_000 })).Status);

        // Goods can arrive, but nobody takes cash out by inventing some. And nobody gets more credit.
        var supplierId = JsonNode.Parse((await _shop.PostAsync("/api/suppliers", new { name = "Nobody" })).Body)!["id"]!.GetValue<Guid>();
        object Receipt(string? paidFrom) => new
        {
            id = Guid.NewGuid(), locationId = _shop.LocationId, supplierId, paidFrom, cashShiftId = paidFrom is null ? (Guid?)null : _shop.ShiftId,
            lines = new[] { new { variantId = book, quantity = 1, unitCost = 500_000 } },
        };
        var paid = await _shop.PostAsync("/api/goods-receipts", Receipt("Drawer"));
        Assert.True(paid.ErrorCode == "shop_stopped", paid.Body);
        Assert.Equal(HttpStatusCode.Created, (await _shop.PostAsync("/api/goods-receipts", Receipt(null))).Status);
        Assert.Equal("shop_stopped", (await _shop.Owner.SendAsync(HttpMethod.Put, $"/api/customers/{Guid.NewGuid()}", new { name = "Friend", phone = "0901234567", creditLimit = 9_000_000 })).ErrorCode);

        // The refusal comes before the question for the password, and does not tell staff more than before.
        Assert.Equal("shop_stopped", (await _shop.PostAsync("/api/staff", new { email = "helper@example.test" })).ErrorCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await staff.Client.SendAsync(HttpMethod.Post, "/api/staff", new { email = "helper@example.test" })).Status);
        // The owner can still close doors.
        Assert.Equal(HttpStatusCode.OK, (await _shop.PostAsync($"/api/staff/{staff.Account.Id}/disable", new { })).Status);

        _shop.Factory.Clock.Skip(Confirmation.Lifetime);
        Assert.Equal("confirmation_needed", (await _shop.Owner.SendAsync(HttpMethod.Post, "/api/security/resume")).ErrorCode);
        await _shop.Owner.ConfirmAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.Owner.SendAsync(HttpMethod.Post, "/api/security/resume")).Status);
        var returned = await _shop.PostAsync("/api/returns", Return(order));
        Assert.True(returned.Status == HttpStatusCode.Created, returned.Body);
        Assert.Null((await _shop.GetAsync<UserResponse>("/api/auth/me")).StoppedAt);
        await _shop.RunWorkerAsync();
        Assert.Single(_shop.Factory.Mailbox.Mails, m => m.Subject.Contains("was stopped"));
        Assert.Single(_shop.Factory.Mailbox.Mails, m => m.Subject.Contains("goes on"));
    }

    [Fact]
    public async Task While_stopped_no_AI_gets_in_and_nothing_waiting_takes_effect()
    {
        await _shop.Owner.ConfirmAsync();
        await _shop.Owner.AddPasskeyAsync(_phone);
        var key = JsonNode.Parse((await _shop.PostAsync("/api/ai-assistants", new { name = "Helper", daysValid = 1 })).Body)!["key"]!.GetValue<string>();
        await _shop.SellOkAsync(await _shop.AddBookAsync(stock: 5));
        await _shop.Owner.SetRefundLimitAsync(1_000_000);
        Assert.NotNull((await _shop.Owner.SetRefundLimitAsync(9_000_000)).Read<ChangeOutcome>().WaitsUntil);
        async Task<HttpStatusCode> KnockAsync()
        {
            var client = _shop.Factory.CreateBrowser();
            client.DefaultRequestHeaders.Add("Authorization", $"Bearer {key}");
            return (await client.SendAsync(HttpMethod.Post, "/api/mcp", new { })).Status;
        }

        Assert.NotEqual(HttpStatusCode.Unauthorized, await KnockAsync());
        await _shop.Owner.SendAsync(HttpMethod.Post, "/api/security/stop");
        Assert.Equal(HttpStatusCode.Unauthorized, await KnockAsync());

        await _shop.RunWorkerAsync();
        _shop.Factory.Clock.Skip(PendingChange.LongestDelay);
        await _shop.RunWorkerAsync();
        Assert.Equal(1_000_000, await _shop.Database.QueryAsync<decimal>("SELECT daily_refund_limit FROM shop_security"));
        // Money that somebody approved before does not leave either. This one is unknown, so there is nothing to do once it begins.
        await _shop.Database.ExecuteAsync(
            "INSERT INTO outbox_messages (id, kind, subject_id, created_at, next_attempt_at, attempts) VALUES (gen_random_uuid(), 'gateway-refund', gen_random_uuid(), now(), now(), 0)");
        await _shop.RunOutboxAsync();
        Assert.Equal(1, await _shop.CountAsync("outbox_messages", "kind = 'gateway-refund' AND done_at IS NULL AND attempts = 0"));
        await using var scope = _shop.Factory.Services.CreateAsyncScope();
        Assert.False(scope.ServiceProvider.GetServices<IOutboxGate>().Single(g => g.Kind == "gateway-refund").IsOpen);

        // After the stop, the owner has a whole day once more to find what a thief asked for.
        var owner = _shop.Factory.CreateBrowser();
        await owner.SignInAsync(_phone);
        Assert.Equal(HttpStatusCode.NoContent, (await owner.SendAsync(HttpMethod.Post, "/api/security/resume")).Status);
        await _shop.RunWorkerAsync();
        Assert.Equal(1_000_000, await _shop.Database.QueryAsync<decimal>("SELECT daily_refund_limit FROM shop_security"));
        _shop.Factory.Clock.Skip(TimeSpan.FromHours(25));
        await _shop.RunWorkerAsync();
        Assert.Equal(9_000_000, await _shop.Database.QueryAsync<decimal>("SELECT daily_refund_limit FROM shop_security"));
        Assert.True(scope.ServiceProvider.GetServices<IOutboxGate>().Single(g => g.Kind == "gateway-refund").IsOpen);
    }

    /// <summary>Somebody who signs in at the same moment must not keep a session.</summary>
    [Fact]
    public async Task A_thief_cannot_slip_through_while_the_shop_stops()
    {
        var thief = await _shop.Factory.SignInAsync();
        await _shop.Database.OverlapInOrderAsync($"SELECT 1 FROM users WHERE email = '{ShopFactory.OwnerEmail}' FOR UPDATE",
            () => _shop.Owner.SendAsync(HttpMethod.Post, "/api/security/stop"),
            () => thief.SendAsync(HttpMethod.Post, "/api/auth/end-other-sessions"));
        Assert.Equal(HttpStatusCode.Unauthorized, (await thief.SendAsync(HttpMethod.Get, "/api/products")).Status);
        Assert.Equal(HttpStatusCode.OK, (await _shop.Owner.SendAsync(HttpMethod.Get, "/api/products")).Status);
    }

    [Fact]
    public async Task The_owner_sees_what_one_account_did()
    {
        var (staff, other) = (await _shop.AddStaffAsync([Permission.Sell, Permission.TakeReturns], 100), await _shop.AddStaffAsync([Permission.ViewAuditLog]));
        var book = await _shop.AddBookAsync(stock: 10);
        await staff.Client.SendAsync(HttpMethod.Post, "/api/counter-sales", Sale(book));
        var cheap = await staff.Client.SendAsync(HttpMethod.Post, "/api/counter-sales", new
        {
            id = Guid.NewGuid(), locationId = _shop.LocationId, expectedTotal = 40_000, discount = new { percent = 50 },
            lines = new[] { new { variantId = book, quantity = 1 } },
        });
        Assert.True(cheap.Status == HttpStatusCode.Created, cheap.Body);
        Assert.Equal(HttpStatusCode.Created, (await staff.Client.SendAsync(HttpMethod.Post, "/api/returns", Return(cheap.Read<OrderResponse>()))).Status);
        await _shop.SellOkAsync(book);
        // An exchange pays nothing back.
        var sold = (await staff.Client.SendAsync(HttpMethod.Post, "/api/counter-sales", Sale(book))).Read<OrderResponse>();
        var exchanged = await staff.Client.SendAsync(HttpMethod.Post, "/api/exchanges", new
        {
            id = Guid.NewGuid(), orderId = sold.Id, returnedLines = new[] { new { orderLineId = sold.Lines[0].Id, quantity = 1, condition = "Resellable" } },
            lines = new[] { new { variantId = book, quantity = 1 } }, expectedDifference = 0,
        });
        Assert.True(exchanged.Status == HttpStatusCode.Created, exchanged.Body);

        var work = await _shop.GetAsync<AccountWorkResponse>($"/api/accounts/{staff.Account.Id}/work?days=1");
        var figures = work.Figures.ToDictionary(f => f.Name, f => (f.Count, f.Amount));
        Assert.Equal((4, 280_000m), figures["Sales"]);
        Assert.Equal((1, 40_000m), figures["Discounts by hand"]);
        Assert.Equal((1, 40_000m), figures["Money paid back"]);
        Assert.Equal((0, 0m), figures["Cash taken out of a drawer"]);
        Assert.True(Assert.Single(work.Sessions).IsOpen);
        Assert.Equal(HttpStatusCode.Forbidden, (await other.Client.SendAsync(HttpMethod.Get, $"/api/accounts/{staff.Account.Id}/work")).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await _shop.Owner.SendAsync(HttpMethod.Get, $"/api/accounts/{Guid.NewGuid()}/work")).Status);

        var entries = await _shop.GetAsync<List<AuditEntryResponse>>($"/api/audit-log?account={staff.Account.Id}");
        Assert.NotEmpty(entries);
        Assert.All(entries, e => Assert.Equal(staff.Account.Email, e.Actor.Name));
    }

    [Fact]
    public async Task An_account_that_gives_away_far_too_much_is_worth_one_message()
    {
        var book = await _shop.AddBookAsync(stock: 100);
        for (var i = 0; i < 10; i++)
        {
            await _shop.SellOkAsync(book);
        }

        // About 89,000 a day.
        _shop.Factory.Clock.Skip(TimeSpan.FromDays(10));
        var owner = await _shop.Factory.SignInAsync();
        async Task ReturnOneAsync(HttpClient client)
        {
            var sold = (await client.SendAsync(HttpMethod.Post, "/api/counter-sales", Sale(book))).Read<OrderResponse>();
            var back = await client.SendAsync(HttpMethod.Post, "/api/returns", Return(sold));
            Assert.True(back.Status == HttpStatusCode.Created, back.Body);
        }

        await ReturnOneAsync(owner);
        Assert.Equal(0, await LookAsync());
        await ReturnOneAsync(owner);
        Assert.Equal(1, await LookAsync());
        await ReturnOneAsync(owner);
        Assert.Equal(1, await LookAsync());
        Assert.Contains("paid money back 2 times in the last 24 hours, 160000 VND together", _shop.Factory.Mailbox.Mails.Single(m => m.Subject.Contains("gives away")).Body);
    }

    private async Task<int> LookAsync()
    {
        await using (var scope = _shop.Factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<ISecurityWorker>().LookForUnusualAsync(CancellationToken.None);
        }

        await _shop.RunWorkerAsync();
        return _shop.Factory.Mailbox.Mails.Count(m => m.Subject.Contains("gives away"));
    }

    private object Sale(Guid variant) => new
    {
        id = Guid.NewGuid(), locationId = _shop.LocationId, expectedTotal = 80_000, lines = new[] { new { variantId = variant, quantity = 1 } },
    };

    private static object Return(OrderResponse order) => new
    {
        id = Guid.NewGuid(), orderId = order.Id, lines = new[] { new { orderLineId = order.Lines[0].Id, quantity = 1, condition = "Resellable" } },
    };
}
