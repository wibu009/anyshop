using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Catalog.Application.Products;
using AnyShop.Modules.Identity.Application.Accounts;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Inventory.Application.Locations.GetLocations;
using AnyShop.Modules.Inventory.Application.Stock.GetStockMovements;
using AnyShop.Modules.Orders.Application.Orders.GetOrder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;

namespace AnyShop.IntegrationTests.Identity;

public sealed class AccountTests : IAsyncLifetime
{
    private static readonly Dictionary<string, string> AiAccountsOn = new() { [AiAgentAccounts.Setting] = "true" };
    private TestDatabase _database = null!;

    public async ValueTask InitializeAsync() => _database = await TestDatabase.CreateAsync();

    public ValueTask DisposeAsync() => _database.DisposeAsync();

    [Fact]
    public async Task Owner_and_ai_agent_both_sign_in_and_records_show_who_acted()
    {
        await using var factory = Development(AiAccountsOn);
        var owner = await factory.SignInAsync();
        var agent = await factory.SignInAsync(AiAgentAccounts.OwnerEmail, AiAgentAccounts.OwnerPassword);
        var sandbox = (await agent.GetFromJsonAsync<List<LocationResponse>>("/api/locations"))!
            .Single(l => l.Name == AiAgentAccounts.LocationName).Id;

        // Publishing is a decision, so the person does it even in local development.
        await owner.PublishAsync(new Change("productTypes", "ai-book", new { name = "AI - Book", attributes = Array.Empty<object>() }));
        var type = (await agent.GetFromJsonAsync<List<IdOnly>>("/api/product-types"))!.Single();
        var product = await SendAsync<ProductResponse>(agent, "/api/products",
            new { productTypeId = type.Id, name = "AI - Dune", sku = "AI-DUNE", price = 80_000 });
        var variantId = product.Variants.Single().Id;

        await SendAsync<IdOnly>(owner, "/api/goods-receipts",
            new { id = Guid.NewGuid(), locationId = sandbox, lines = new[] { new { variantId, quantity = 10, unitCost = 50_000 } } });
        await SendAsync<IdOnly>(agent, "/api/cash-shifts", new { id = Guid.NewGuid(), locationId = sandbox, openingFloat = 0 });
        var order = await SendAsync<OrderResponse>(agent, "/api/counter-sales",
            new { id = Guid.NewGuid(), locationId = sandbox, expectedTotal = 80_000, lines = new[] { new { variantId, quantity = 1 } } });
        order = await SendAsync<OrderResponse>(owner, "/api/returns",
            new { id = Guid.NewGuid(), orderId = order.Id, lines = new[] { new { orderLineId = order.Lines[0].Id, quantity = 1, condition = "Resellable" } } });

        // Making an exception for a late return is up to a person (rule 7.8).
        var late = await SendAsync<OrderResponse>(agent, "/api/counter-sales",
            new { id = Guid.NewGuid(), locationId = sandbox, expectedTotal = 80_000, lines = new[] { new { variantId, quantity = 1 } } });
        await _database.ExecuteAsync($"UPDATE orders SET returnable_until = now() - interval '1 minute' WHERE id = '{late.Id}'");
        var exception = new
        {
            id = Guid.NewGuid(), orderId = late.Id, allowLate = true,
            lines = new[] { new { orderLineId = late.Lines[0].Id, quantity = 1, condition = "Resellable" } },
        };
        Assert.Equal(HttpStatusCode.Forbidden, (await agent.SendAsync(HttpMethod.Post, "/api/returns", exception)).Status);
        Assert.Equal("Human", (await SendAsync<OrderResponse>(owner, "/api/returns", exception)).Returns.Single().Actor.Type);

        var human = new ActorResponse("Human", ShopFactory.OwnerEmail, null);
        var ai = new ActorResponse("AiAgent", AiAgentAccounts.OwnerEmail, null);
        Assert.Equal((ai, ai, human, human),
            (order.Actor, order.Payments.Single().Actor, order.Refunds.Single().Actor, order.Returns.Single().Actor));
        var movements = await agent.GetFromJsonAsync<List<MovementResponse>>("/api/stock-movements", ShopFactory.Json);
        Assert.Equal([("Return", human), ("Sale", ai), ("Return", human), ("Sale", ai), ("Receipt", human)], movements!.Select(m => (m.Reason, m.Actor)));
        Assert.Equal("Human", await _database.QueryAsync<string>("SELECT actor_type FROM goods_receipts"));
    }

    [Fact]
    public async Task Restarting_with_other_settings_leaves_existing_accounts_unchanged()
    {
        await using (var first = Development([]))
        {
            await first.SignInAsync();
        }

        const string Accounts = "SELECT string_agg(u::text, E'\\n' ORDER BY id) FROM users u WHERE NOT is_sample";
        var before = await _database.QueryAsync<string>(Accounts);

        await using var second = Development(new(AiAccountsOn)
        {
            ["Owner:Email"] = "someone.else@example.test", ["Owner:Password"] = "another-password",
        });
        await second.SignInAsync();

        Assert.Equal(before, await _database.QueryAsync<string>(Accounts));
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public async Task The_application_refuses_to_start_with_ai_accounts_outside_development(string environment)
    {
        await using var factory = new ShopFactory(_database.ConnectionString) { EnvironmentName = environment, Settings = AiAccountsOn };

        var error = Assert.ThrowsAny<Exception>(factory.CreateBrowser);

        Assert.Contains("allowed only in Development", error.ToString());
        Assert.Equal(0, await _database.QueryAsync<long>("SELECT count(*) FROM information_schema.tables WHERE table_schema = 'public'"));
    }

    [Fact]
    public async Task An_ai_account_left_in_the_database_stops_working_when_the_setting_is_off()
    {
        await using (var development = Development(AiAccountsOn))
        {
            await development.SignInAsync(AiAgentAccounts.OwnerEmail, AiAgentAccounts.OwnerPassword);
        }

        await using var production = new ShopFactory(_database.ConnectionString) { EnvironmentName = "Production" };
        await production.SignInAsync();
        await Assert.ThrowsAsync<HttpRequestException>(
            () => production.SignInAsync(AiAgentAccounts.OwnerEmail, AiAgentAccounts.OwnerPassword));
    }

    [Fact]
    public async Task A_session_ends_when_its_account_is_gone()
    {
        await using var factory = Development(AiAccountsOn);
        var agent = await factory.SignInAsync(AiAgentAccounts.OwnerEmail, AiAgentAccounts.OwnerPassword);
        Assert.Equal(HttpStatusCode.OK, (await agent.GetAsync("/api/products")).StatusCode);

        await _database.ExecuteAsync("DELETE FROM users WHERE is_sample");

        Assert.Equal(HttpStatusCode.Unauthorized, (await agent.GetAsync("/api/products")).StatusCode);
    }

    [Theory]
    [InlineData(ShopFactory.OwnerEmail, "wrong-password")]
    [InlineData("nobody@example.test", ShopFactory.OwnerPassword)]
    [InlineData(null, null)]
    public async Task Wrong_credentials_are_refused_with_one_message(string? email, string? password)
    {
        await using var factory = Development([]);
        var response = await factory.CreateBrowser().PostAsJsonAsync("/api/auth/sign-in", new { email, password });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("The email or password is wrong.", await response.Content.ReadAsStringAsync());
        Assert.False(response.Headers.Contains("Set-Cookie"));
    }

    [Fact]
    public async Task Everything_except_signing_in_needs_an_account()
    {
        await using var factory = Development([]);
        var client = factory.CreateBrowser();
        var routes = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            // A load balancer asks it, and it only says that the server works.
            .Where(e => e.RoutePattern.RawText != "/api/health")
            .Where(e => !e.RoutePattern.RawText!.Contains("/auth/sign-") && !e.RoutePattern.RawText.EndsWith("/cancel-by-link")
                && !e.RoutePattern.RawText.Contains("/web-shop/")
                // Guests at a table have no account (rule 5.24).
                && !e.RoutePattern.RawText.Contains("/tables/{code}")
                // The signature decides, not an account.
                && !e.RoutePattern.RawText.EndsWith("/gateways/{key}/notify") && !e.RoutePattern.RawText.EndsWith("/carriers/{id:guid}/notify")
                // It believes nothing, and only makes the shop ask the carrier.
                && !e.RoutePattern.RawText.EndsWith("/carriers/{id:guid}/events")).ToList();
        Assert.True(routes.Count >= 14);

        foreach (var route in routes)
        {
            var method = route.Metadata.GetRequiredMetadata<HttpMethodMetadata>().HttpMethods[0];
            var path = route.RoutePattern.RawText!.Replace("{id:guid}", Guid.NewGuid().ToString()).Replace("{number:int}", "1");
            using var request = new HttpRequestMessage(new HttpMethod(method), path);
            request.Content = method == "GET" ? null : JsonContent.Create(new { });
            var response = await client.SendAsync(request);
            Assert.True(response.StatusCode == HttpStatusCode.Unauthorized, $"{method} {path} answered {response.StatusCode}");
        }
    }

    [Fact]
    public async Task The_currency_cannot_change_after_the_first_order()
    {
        await using var shop = new Shop();
        await shop.InitializeAsync();
        var usd = new Dictionary<string, string> { ["Shop:Currency"] = "USD" };

        await using (var early = new ShopFactory(shop.Database.ConnectionString) { Settings = usd })
        {
            early.CreateBrowser();
        }

        await shop.SellOkAsync(await shop.AddBookAsync(stock: 1));
        await using var late = new ShopFactory(shop.Database.ConnectionString) { Settings = usd };
        Assert.Contains("currency cannot change", Assert.ThrowsAny<Exception>(late.CreateBrowser).ToString());
    }

    private ShopFactory Development(Dictionary<string, string> settings) =>
        new(_database.ConnectionString) { EnvironmentName = "Development", Settings = settings };

    private static async Task<T> SendAsync<T>(HttpClient client, string path, object body)
    {
        var response = await client.PostAsJsonAsync(path, body);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<T>(ShopFactory.Json))!;
    }

    private sealed record IdOnly(Guid Id);
}
