using System.Net;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using AnyShop.Common.Application.Access;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Catalog.Application.Products;
using AnyShop.Modules.Identity.Application.Staff;
using AnyShop.Modules.Identity.Application.Users;
using AnyShop.Modules.Orders.Application.Orders.GetOrder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.IntegrationTests.Identity;

/// <summary>The section "Stolen staff account" in docs/SECURITY.md: only assigned locations and tasks, within limits.</summary>
public sealed class StolenStaffTests(Shop shop) : IClassFixture<Shop>
{
    /// <summary>What everyone with an account may read. Everything else must refuse someone whose role allows nothing.</summary>
    private static readonly string[] ForEveryone =
    [
        "GET /api/auth/me", "POST /api/auth/sign-in", "POST /api/auth/sign-in/passkey/start", "POST /api/auth/sign-in/passkey/finish",
        "POST /api/auth/sign-out", "POST /api/auth/confirm/start", "POST /api/auth/confirm", "POST /api/auth/end-other-sessions",
        "PUT /api/auth/password", "GET /api/auth/passkeys", "POST /api/auth/passkeys/start", "POST /api/auth/passkeys",
        "POST /api/auth/passkeys/{id:guid}/remove", "GET /api/auth/sessions", "POST /api/auth/sessions/{id:guid}/end",
        "POST /api/auth/authenticator/start", "POST /api/auth/authenticator", "POST /api/auth/authenticator/remove",
        "POST /api/security/cancel-by-link", "GET /api/shop", "GET /api/configuration/settings",
        "GET /api/categories", "GET /api/locations", "GET /api/product-types", "GET /api/products", "GET /api/stock-levels",
    ];

    [Fact]
    public async Task A_role_without_permissions_opens_nothing()
    {
        var staff = await shop.AddStaffAsync([]);
        var routes = shop.Factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            // A load balancer asks it, and it only says that the server works.
            .Where(e => e.RoutePattern.RawText != "/api/health")
            .Where(e => !e.RoutePattern.RawText!.Contains("/mcp") && !e.RoutePattern.RawText.Contains("/web-shop/")
                // Guests at a table have no account (rule 5.24).
                && !e.RoutePattern.RawText.Contains("/tables/{code}")
                // Its signature decides, not an account.
                && !e.RoutePattern.RawText.EndsWith("/gateways/{key}/notify")
                // Carriers have no account, and nobody believes this message.
                && !e.RoutePattern.RawText.EndsWith("/carriers/{id:guid}/events")
                // Only the key of a worker opens it.
                && !e.RoutePattern.RawText.Contains("/work/"))
            .Select(e => (Method: e.Metadata.GetRequiredMetadata<HttpMethodMetadata>().HttpMethods[0], Path: "/" + e.RoutePattern.RawText!.TrimStart('/'))).ToList();
        Assert.Empty(ForEveryone.Except(routes.Select(r => $"{r.Method} {r.Path}")));

        foreach (var (method, path) in routes.Where(r => !ForEveryone.Contains($"{r.Method} {r.Path}")))
        {
            var url = Regex.Replace(path, @"\{\w+:guid\}", _ => Guid.NewGuid().ToString()).Replace("{number:int}", "1").Replace("{id:long}", "1").Replace("{key}", "book-shop");
            var reply = await staff.Client.SendAsync(
                new HttpMethod(method), $"{url}?isOpen=true&code=1&locationId={Guid.NewGuid()}", method == "GET" ? null : new { });
            Assert.True(reply.Status == HttpStatusCode.Forbidden, $"{method} {path} answered {reply.Status}: {reply.Body}");
        }
    }

    [Fact]
    public async Task Staff_see_and_change_only_their_own_locations()
    {
        var elsewhere = await shop.AddLocationAsync();
        var book = await shop.AddBookAsync(stock: 5);
        var order = await shop.SellOkAsync(book);
        var receipt = await shop.ReceiveAsync(book, 1, 1);
        var phone = await shop.AddPhoneAsync(1, $"LOC-{Guid.NewGuid():N}");
        var count = (await shop.PostAsync("/api/stock-counts", new { id = Guid.NewGuid(), locationId = shop.LocationId, variantIds = new[] { book } }));
        var staff = await shop.AddStaffAsync(Enum.GetValues<Permission>(), 100, locationId: elsewhere);
        Task<Reply> GetAsync(string path) => staff.Client.SendAsync(HttpMethod.Get, path);
        Task<Reply> PostAsync(string path, object body) => staff.Client.SendAsync(HttpMethod.Post, path, body);
        var countId = JsonNode.Parse(count.Body)!["id"]!.GetValue<Guid>();

        Assert.Equal(elsewhere, JsonNode.Parse((await GetAsync("/api/locations")).Body)!.AsArray().Single()!["id"]!.GetValue<Guid>());
        foreach (var list in new[] { "orders", "stock-levels", "stock-movements", "stock-units", "goods-receipts", "stock-counts", "cash-shifts" })
        {
            Assert.Equal("[]", (await GetAsync($"/api/{list}")).Body);
        }

        var line = new { orderLineId = order.Lines[0].Id, quantity = 1, condition = "Resellable" };
        var unit = JsonNode.Parse((await shop.Owner.SendAsync(HttpMethod.Get, $"/api/stock-units?variantId={phone}")).Body)![0]!["id"]!.GetValue<Guid>();
        foreach (var attempt in new[]
        {
            await GetAsync($"/api/orders/{order.Id}"), await GetAsync($"/api/cash-shifts/{shop.ShiftId}"), await GetAsync($"/api/stock-counts/{countId}"),
            await GetAsync($"/api/goods-receipts/{JsonNode.Parse(receipt.Body)!["id"]}"),
            await PostAsync("/api/returns", new { id = Guid.NewGuid(), orderId = order.Id, lines = new[] { line } }),
            await PostAsync("/api/returns/quote", new { orderId = order.Id, lines = new[] { line } }),
            await PostAsync("/api/exchanges", new
            {
                id = Guid.NewGuid(), orderId = order.Id, returnedLines = new[] { line }, lines = new[] { new { variantId = book, quantity = 1 } }, expectedDifference = 0,
            }),
            await PostAsync($"/api/cash-shifts/{shop.ShiftId}/close", new { countedCash = 0 }),
            await PostAsync("/api/cash-movements", new { id = Guid.NewGuid(), cashShiftId = shop.ShiftId, kind = "Removed", amount = 1, reason = "Theft" }),
            await PostAsync($"/api/stock-counts/{countId}/post", new { }), await PostAsync($"/api/stock-counts/{countId}/cancel", new { }),
            await staff.Client.SendAsync(HttpMethod.Put, $"/api/stock-counts/{countId}/lines", new { lines = Array.Empty<object>() }),
            await staff.Client.SendAsync(HttpMethod.Put, $"/api/stock-units/{unit}/price", new { price = 1 }),
        })
        {
            Assert.True(attempt.Status == HttpStatusCode.NotFound, attempt.Body);
        }

        var sale = new { id = Guid.NewGuid(), locationId = shop.LocationId, expectedTotal = 80_000, lines = new[] { new { variantId = book, quantity = 1 } } };
        foreach (var attempt in new[]
        {
            await PostAsync("/api/counter-sales", sale), await PostAsync("/api/counter-sales/quote", sale),
            await GetAsync($"/api/counter-sales/scan?code=x&locationId={shop.LocationId}"),
            await PostAsync("/api/cash-shifts", new { id = Guid.NewGuid(), locationId = shop.LocationId, openingFloat = 0 }),
            await PostAsync("/api/stock-counts", new { id = Guid.NewGuid(), locationId = shop.LocationId }),
            await PostAsync("/api/goods-receipts", new
            {
                id = Guid.NewGuid(), locationId = shop.LocationId, lines = new[] { new { variantId = book, quantity = 1, unitCost = 1 } },
            }),
            await PostAsync("/api/stock-write-offs", new
            {
                id = Guid.NewGuid(), locationId = shop.LocationId, reason = "Lost", lines = new[] { new { variantId = book, quantity = 1 } },
            }),
        })
        {
            Assert.True(attempt.Status == HttpStatusCode.Forbidden && attempt.Body.Contains("does not work at this location"), attempt.Body);
        }

        Assert.Equal(5, await shop.OnHandAsync(book));
        await shop.PostAsync($"/api/stock-counts/{countId}/cancel", new { });
    }

    [Fact]
    public async Task Discounts_and_refunds_stop_at_the_limits_of_the_role()
    {
        var book = await shop.AddBookAsync(price: 100_000, stock: 10);
        var cashier = await shop.AddStaffAsync([Permission.Sell, Permission.TakeReturns], maxDiscountPercent: 10, maxRefund: 95_000);
        async Task<Reply> SellAsync(HttpClient client, decimal percent) => await client.SendAsync(HttpMethod.Post, "/api/counter-sales", new
        {
            id = Guid.NewGuid(), locationId = shop.LocationId, expectedTotal = 100_000 - (percent * 1_000), discount = new { percent },
            lines = new[] { new { variantId = book, quantity = 1 } },
        });
        async Task<Reply> ReturnAsync(HttpClient client, OrderResponse order) => await client.SendAsync(HttpMethod.Post, "/api/returns", new
        {
            id = Guid.NewGuid(), orderId = order.Id, lines = new[] { new { orderLineId = order.Lines[0].Id, quantity = 1, condition = "Resellable" } },
        });

        var tooMuch = await SellAsync(cashier.Client, 11);
        Assert.True(tooMuch.Status == HttpStatusCode.BadRequest && tooMuch.Body.Contains("at most 10%"), tooMuch.Body);
        var cheap = (await SellAsync(cashier.Client, 10)).Read<OrderResponse>();
        var dear = (await SellAsync(cashier.Client, 0)).Read<OrderResponse>();
        Assert.Equal(HttpStatusCode.Created, (await ReturnAsync(cashier.Client, cheap)).Status);
        Assert.Equal("refund_over_limit", (await ReturnAsync(cashier.Client, dear)).ErrorCode);

        // Splitting the return does not help: the limit is for the whole order.
        var several = (await cashier.Client.SendAsync(HttpMethod.Post, "/api/counter-sales", new
        {
            id = Guid.NewGuid(), locationId = shop.LocationId, expectedTotal = 180_000, discount = new { percent = 10 },
            lines = new[] { new { variantId = book, quantity = 2 } },
        })).Read<OrderResponse>();
        Task<Reply> OnePieceAsync() => cashier.Client.SendAsync(HttpMethod.Post, "/api/returns", new
        {
            id = Guid.NewGuid(), orderId = several.Id, lines = new[] { new { orderLineId = several.Lines[0].Id, quantity = 1, condition = "Resellable" } },
        });
        Assert.Equal(HttpStatusCode.Created, (await OnePieceAsync()).Status);
        Assert.Equal("refund_over_limit", (await OnePieceAsync()).ErrorCode);
        Assert.Equal(1, await shop.CountAsync("returns", $"order_id IN ('{cheap.Id}', '{dear.Id}')"));

        // Someone with higher limits does it.
        Assert.Equal(HttpStatusCode.Created, (await ReturnAsync(shop.Owner, dear)).Status);
        Assert.Equal(HttpStatusCode.Created, (await SellAsync(shop.Owner, 50)).Status);
    }

    [Fact]
    public async Task Late_returns_need_the_permission()
    {
        var order = await shop.SellOkAsync(await shop.AddBookAsync(stock: 1));
        await shop.Database.ExecuteAsync($"UPDATE orders SET returnable_until = now() - interval '1 minute' WHERE id = '{order.Id}'");
        var body = new
        {
            id = Guid.NewGuid(), orderId = order.Id, allowLate = true, lines = new[] { new { orderLineId = order.Lines[0].Id, quantity = 1, condition = "Resellable" } },
        };
        var cashier = await shop.AddStaffAsync([Permission.TakeReturns]);
        var manager = await shop.AddStaffAsync([Permission.TakeReturns, Permission.AllowLateReturns]);
        Assert.Equal(HttpStatusCode.Forbidden, (await cashier.Client.SendAsync(HttpMethod.Post, "/api/returns", body)).Status);
        Assert.Equal(HttpStatusCode.Created, (await manager.Client.SendAsync(HttpMethod.Post, "/api/returns", body)).Status);
    }

    [Fact]
    public async Task Costs_and_profit_are_only_for_those_who_may_see_them()
    {
        var book = await shop.AddBookAsync(stock: 5, unitCost: 54_321);
        var phone = await shop.AddPhoneAsync(1, $"COST-{Guid.NewGuid():N}");
        var order = await shop.SellOkAsync(book);
        Permission[] work = [Permission.Sell, Permission.ViewOrders, Permission.ViewLedger, Permission.ManageProducts, Permission.ReceiveGoods];
        var (blind, seeing) = (await shop.AddStaffAsync(work), await shop.AddStaffAsync([.. work, Permission.ViewCosts]));
        foreach (var path in new[] { "products", $"orders/{order.Id}", $"stock-movements?variantId={book}", "goods-receipts", $"stock-units?variantId={phone}" })
        {
            var (hidden, shown) = (await blind.Client.SendAsync(HttpMethod.Get, $"/api/{path}"), await seeing.Client.SendAsync(HttpMethod.Get, $"/api/{path}"));
            var secret = path.StartsWith("stock-units") ? "3000000" : "54321";
            Assert.True(!hidden.Body.Contains(secret) && shown.Body.Contains(secret), $"{path}: {hidden.Body}");
        }

        var renamed = await blind.Client.SendAsync(HttpMethod.Put, $"/api/variants/{book}/barcode", new { barcode = $"{Guid.NewGuid():N}" });
        Assert.Null(renamed.Read<VariantResponse>().AverageCost);
    }

    [Fact]
    public async Task Receiving_goods_does_not_set_prices_and_a_till_does_not_show_closed_drawers()
    {
        var phone = await shop.AddPhoneAsync(0);
        var staff = await shop.AddStaffAsync([Permission.ReceiveGoods, Permission.Sell]);
        Task<Reply> ReceiveAsync(decimal? price) => staff.Client.SendAsync(HttpMethod.Post, "/api/goods-receipts", new
        {
            id = Guid.NewGuid(), locationId = shop.LocationId, lines = new[] { new { variantId = phone, serials = new[] { $"{Guid.NewGuid():N}" }, unitCost = 1, price } },
        });
        Assert.Equal(HttpStatusCode.Forbidden, (await ReceiveAsync(1)).Status);
        Assert.Equal(HttpStatusCode.Created, (await ReceiveAsync(null)).Status);

        var shift = await shop.OpenShiftAsync($"R-{Guid.NewGuid():N}", 5);
        await shop.PostAsync($"/api/cash-shifts/{shift}/close", new { countedCash = 5 });
        Assert.DoesNotContain(shift.ToString(), (await staff.Client.SendAsync(HttpMethod.Get, "/api/cash-shifts")).Body);
    }

    [Fact]
    public async Task Closing_an_account_or_changing_its_role_works_with_the_next_request()
    {
        var staff = await shop.AddStaffAsync([Permission.ViewOrders]);
        Assert.Equal(HttpStatusCode.OK, (await staff.Client.SendAsync(HttpMethod.Get, "/api/orders")).Status);

        var other = await shop.AddStaffAsync([]);
        await shop.Owner.ConfirmAsync();
        var changed = await shop.Owner.SendAsync(HttpMethod.Put, $"/api/staff/{staff.Account.Id}",
            new { staff.Account.Name, other.Account.RoleId, locationIds = new[] { shop.LocationId } });
        Assert.True(changed.Status == HttpStatusCode.OK, changed.Body);
        Assert.Equal(HttpStatusCode.Forbidden, (await staff.Client.SendAsync(HttpMethod.Get, "/api/orders")).Status);

        Assert.True((await shop.PostAsync($"/api/staff/{staff.Account.Id}/disable", new { })).Read<StaffResponse>().IsDisabled);
        Assert.Equal(HttpStatusCode.Unauthorized, (await staff.Client.SendAsync(HttpMethod.Get, "/api/products")).Status);
        Assert.Equal("sign_in_failed", (await staff.Client.SignInAsync(staff.Account.Email, staff.Password)).ErrorCode);
        await shop.PostAsync($"/api/staff/{staff.Account.Id}/enable", new { });
        Assert.Equal(HttpStatusCode.NoContent, (await staff.Client.SignInAsync(staff.Account.Email, staff.Password)).Status);
    }

    [Fact]
    public async Task The_password_from_the_owner_only_opens_the_way_to_a_new_one()
    {
        var staff = await shop.AddStaffAsync([Permission.ViewOrders]);
        var device = new SoftwareAuthenticator();
        await staff.Client.ConfirmAsync(staff.Password);
        Assert.Equal(HttpStatusCode.OK, (await staff.Client.AddPasskeyAsync(device)).Status);

        await shop.Owner.ConfirmAsync();
        await shop.PostAsync($"/api/staff/{staff.Account.Id}/reset", new { password = "temporary-password" });
        Assert.Equal(HttpStatusCode.Unauthorized, (await staff.Client.SendAsync(HttpMethod.Get, "/api/products")).Status);
        Assert.Equal("passkey_refused", (await staff.Client.SignInAsync(device)).ErrorCode);
        await staff.Client.SignInAsync(staff.Account.Email, "temporary-password");

        var me = (await staff.Client.SendAsync(HttpMethod.Get, "/api/auth/me")).Read<UserResponse>();
        Assert.True(me is { MustChangePassword: true, Permissions.Count: 0 });
        Assert.Equal(HttpStatusCode.Forbidden, (await staff.Client.SendAsync(HttpMethod.Get, "/api/orders")).Status);
        Assert.Equal("[]", (await staff.Client.SendAsync(HttpMethod.Get, "/api/stock-levels")).Body);
        await staff.Client.ConfirmAsync("temporary-password");
        Task<Reply> ChooseAsync(string password) => staff.Client.SendAsync(HttpMethod.Put, "/api/auth/password", new { password });
        Assert.Equal(HttpStatusCode.BadRequest, (await ChooseAsync("temporary-password")).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await ChooseAsync("short")).Status);
        Assert.Equal(HttpStatusCode.OK, (await ChooseAsync("a-brand-new-one")).Status);
        Assert.Equal(HttpStatusCode.OK, (await staff.Client.SendAsync(HttpMethod.Get, "/api/orders")).Status);
    }

    [Fact]
    public async Task Staff_cannot_make_themselves_more_powerful()
    {
        var staff = await shop.AddStaffAsync(Enum.GetValues<Permission>(), 100);
        await staff.Client.ConfirmAsync(staff.Password);
        foreach (var attempt in new[]
        {
            await staff.Client.SendAsync(HttpMethod.Get, "/api/staff"), await staff.Client.SendAsync(HttpMethod.Get, "/api/security"),
            await staff.Client.SendAsync(HttpMethod.Put, $"/api/staff/{staff.Account.Id}", new { staff.Account.Name, staff.Account.RoleId, allLocations = true }),
            await staff.Client.SendAsync(HttpMethod.Put, $"/api/roles/{staff.Account.RoleId}", new { name = "Boss", permissions = new[] { "Sell" }, maxDiscountPercent = 100 }),
            await staff.Client.SetRefundLimitAsync(null), await staff.Client.SendAsync(HttpMethod.Post, "/api/ai-assistants", new { name = "Spy", daysValid = 90 }),
        })
        {
            Assert.Equal(HttpStatusCode.Forbidden, attempt.Status);
        }

        // And the owner's account is not staff, so nobody can close or reset it this way.
        await shop.Owner.ConfirmAsync();
        var ownerId = (await shop.GetAsync<UserResponse>("/api/auth/me")).Id;
        Assert.Equal(HttpStatusCode.NotFound, (await shop.PostAsync($"/api/staff/{ownerId}/disable", new { })).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await shop.PostAsync($"/api/staff/{ownerId}/reset", new { password = "another-password" })).Status);
    }

    [Fact]
    public async Task Mistakes_in_staff_and_roles_are_explained()
    {
        await shop.Owner.ConfirmAsync();
        var role = (await shop.AddStaffAsync([])).Account.RoleId;
        Task<Reply> AddAsync(string? email, string? password = "long-enough", Guid? roleId = null, bool all = true, Guid? location = null) => shop.PostAsync("/api/staff",
            new { email, name = "X", password, roleId = roleId ?? role, allLocations = all, locationIds = location is null ? null : new[] { location.Value } });

        foreach (var reply in new[]
        {
            await AddAsync("not an email"), await AddAsync(null), await AddAsync("x@example.test", "short"), await AddAsync("x@example.test", null),
            await AddAsync("x@example.test", roleId: Guid.NewGuid()), await AddAsync("x@example.test", all: false),
            await AddAsync("x@example.test", all: false, location: Guid.NewGuid()), await AddAsync(ShopFactory.OwnerEmail.ToUpperInvariant()),
            await AddAsync("ai.someone@anyshop.local"),
            await shop.PostAsync("/api/roles", new { name = "R", permissions = new[] { "Everything" }, maxDiscountPercent = 0 }),
            await shop.PostAsync("/api/roles", new { name = "R", permissions = new[] { "Sell" }, maxDiscountPercent = 101 }),
            await shop.PostAsync("/api/roles", new { name = "R", permissions = new[] { "Sell" } }),
            await shop.PostAsync("/api/roles", new { name = "Cashier", permissions = new[] { "Sell" }, maxDiscountPercent = 0 }),
        })
        {
            Assert.True(reply.Status == HttpStatusCode.BadRequest, reply.Body);
        }
    }
}
