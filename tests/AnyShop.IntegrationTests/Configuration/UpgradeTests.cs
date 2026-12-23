using System.Net;
using AnyShop.Common.Infrastructure.Data;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Catalog.Application.Products;
using AnyShop.Modules.Configuration.Application.Versions.GetConfiguration;
using AnyShop.Modules.Identity.Application.Users;
using AnyShop.Modules.Orders.Application.Orders.GetOrder;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace AnyShop.IntegrationTests.Configuration;

public sealed class UpgradeTests
{
    [Fact]
    public async Task A_shop_from_before_versions_keeps_its_types_and_can_publish()
    {
        await using var database = await TestDatabase.CreateAsync();
        await MigrateToAsync(database, "StockRowVersion");
        // Milestone 1 allowed names that differ only in case, and its attributes had no archived flag.
        var (upper, lower) = (Guid.CreateVersion7(), Guid.CreateVersion7());
        const string Attributes = """[{"key":"a1","name":"Author","kind":0,"required":true,"choices":[]}]""";
        await database.ExecuteAsync(
            $$"""
            INSERT INTO product_types (id, name, tracking_mode, attributes)
            VALUES ('{{upper}}', 'Book', 'Quantity', '{{Attributes}}'), ('{{lower}}', 'book', 'Quantity', '[]');
            INSERT INTO products (id, product_type_id, name, attributes) VALUES ('{{Guid.CreateVersion7()}}', '{{upper}}', 'Dune', '{"a1":"Herbert"}');
            """);

        await using var factory = new ShopFactory(database.ConnectionString);
        var owner = await factory.SignInAsync();

        var first = (await owner.SendAsync(HttpMethod.Get, "/api/configuration")).Read<ConfigurationResponse>();
        Assert.Equal(1, first.Version);
        Assert.Equal(["Book", "book"], first.Sections["productTypes"]!.AsObject().Select(t => t.Value!["name"]!.GetValue<string>()).Order(StringComparer.Ordinal));
        await owner.PublishAsync(new Change("features", "ai-assistant", new { enabled = true }));
        await owner.PublishAsync(new Change("productTypes", lower.ToString(), null));
        Assert.Equal(HttpStatusCode.Created, (await owner.RollBackAsync(toVersion: 1, currentVersion: 3)).Status);
        var product = Assert.Single((await owner.SendAsync(HttpMethod.Get, "/api/products")).Read<List<ProductResponse>>());
        Assert.Equal((upper, "Herbert"), (product.ProductTypeId, product.Attributes["a1"]!.GetValue<string>()));
    }

    /// <summary>Orders, payments and returns from before discounts, tax and cash shifts still add up and can be returned.</summary>
    [Fact]
    public async Task Orders_from_before_milestone_3_keep_working()
    {
        await using var database = await TestDatabase.CreateAsync();
        await MigrateToAsync(database, "DraftEditor");
        var (type, product, variant, location) = (Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7());
        var (order, returnedLine, keptLine, goodsReturn) = (Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7());
        const string Who = "now(), 'Human', '00000000-0000-0000-0000-000000000001'";
        await database.ExecuteAsync(
            $$"""
            INSERT INTO locations (id, name) VALUES ('{{location}}', 'Main shop');
            INSERT INTO product_types (id, key, name, tracking_mode, attributes, is_archived) VALUES ('{{type}}', 'book', 'Book', 'Quantity', '[]', false);
            INSERT INTO products (id, product_type_id, name, attributes) VALUES ('{{product}}', '{{type}}', 'Dune', '{}');
            INSERT INTO variants (id, product_id, sku, price, average_cost) VALUES ('{{variant}}', '{{product}}', 'DUNE', 80000, 50000);
            INSERT INTO orders (id, number, channel, location_id, status, payment_status, fulfillment_status, currency, total, fingerprint, created_at, actor_type, actor_id)
            VALUES ('{{order}}', 'C-000001', 'Counter', '{{location}}', 'Completed', 'PartiallyRefunded', 'Fulfilled', 'VND', 240000, 'x', {{Who}});
            INSERT INTO order_lines (id, order_id, position, variant_id, product_name, sku, quantity, unit_price, line_total, unit_cost)
            VALUES ('{{returnedLine}}', '{{order}}', 1, '{{variant}}', 'Dune', 'DUNE', 1, 80000, 80000, 50000), ('{{keptLine}}', '{{order}}', 2, '{{variant}}', 'Dune', 'DUNE', 2, 80000, 160000, 50000);
            INSERT INTO returns (id, order_id, location_id, fingerprint, created_at, actor_type, actor_id) VALUES ('{{goodsReturn}}', '{{order}}', '{{location}}', 'x', {{Who}});
            INSERT INTO return_lines (id, return_id, order_line_id, quantity, condition) VALUES ('{{Guid.CreateVersion7()}}', '{{goodsReturn}}', '{{returnedLine}}', 1, 'Resellable');
            INSERT INTO payments (id, order_id, method, amount, created_at, actor_type, actor_id) VALUES ('{{Guid.CreateVersion7()}}', '{{order}}', 'Cash', 240000, {{Who}});
            INSERT INTO refunds (id, order_id, return_id, method, amount, created_at, actor_type, actor_id) VALUES ('{{Guid.CreateVersion7()}}', '{{order}}', '{{goodsReturn}}', 'Cash', 80000, {{Who}});
            """);

        await using var factory = new ShopFactory(database.ConnectionString);
        var owner = await factory.SignInAsync();
        var old = (await owner.SendAsync(HttpMethod.Get, $"/api/orders/{order}")).Read<OrderResponse>();
        Assert.Equal((240_000m, 240_000m, 0m, true), (old.Subtotal, old.Total, old.Discount, old.PricesIncludeTax));
        Assert.Equal(80_000, old.Returns.Single().Amount);
        await owner.SendAsync(HttpMethod.Post, "/api/cash-shifts", new { id = Guid.NewGuid(), locationId = location, openingFloat = 500_000 });

        var reply = await owner.SendAsync(HttpMethod.Post, "/api/returns", new
        {
            id = Guid.NewGuid(), orderId = order, lines = new[] { new { orderLineId = keptLine, quantity = 1, condition = "Resellable" } },
        });
        Assert.True(reply.Status == HttpStatusCode.Created, reply.Body);
        Assert.Equal(160_000, reply.Read<OrderResponse>().Refunds.Sum(r => r.Amount));
        var added = await owner.SendAsync(HttpMethod.Post, $"/api/products/{product}/variants", new { price = 1 });
        Assert.Equal("no_new_variants", added.ErrorCode);
        await Assert.ThrowsAsync<Npgsql.PostgresException>(() => database.ExecuteAsync("UPDATE return_lines SET amount = 1"));
    }

    /// <summary>The account from before roles existed stays the owner, with the same password, and an AI account stays an AI.</summary>
    [Fact]
    public async Task Accounts_from_before_milestone_4_keep_their_access()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using (var current = new ShopFactory(database.ConnectionString))
        {
            await current.SignInAsync();
        }

        // A real password hash, moved into a database of the old version.
        var hash = await database.QueryAsync<string>($"SELECT password_hash FROM users WHERE email = '{ShopFactory.OwnerEmail}'");
        await using var old = await TestDatabase.CreateAsync();
        await MigrateToAsync(old, "CountAndRegisterRules");
        await old.ExecuteAsync(
            $"""
            INSERT INTO users (id, email, password_hash, type, is_sample) VALUES
                ('{Guid.CreateVersion7()}', '{ShopFactory.OwnerEmail}', '{hash}', 'Human', false),
                ('{Guid.CreateVersion7()}', 'ai.owner@anyshop.local', 'x', 'AiAgent', true);
            """);

        await using var factory = new ShopFactory(old.ConnectionString);
        var owner = await factory.SignInAsync();
        var me = (await owner.SendAsync(HttpMethod.Get, "/api/auth/me")).Read<UserResponse>();
        Assert.True(me is { IsOwner: true, Type: "Human", MustChangePassword: false, LocationIds: null, HasPasskey: false });
        Assert.Equal(HttpStatusCode.OK, (await owner.SendAsync(HttpMethod.Get, "/api/staff")).Status);
        Assert.Equal("AiAgent", await old.QueryAsync<string>("SELECT type FROM users WHERE email = 'ai.owner@anyshop.local' AND is_owner"));
    }

    private static async Task MigrateToAsync(TestDatabase database, string migration)
    {
        var designTime = typeof(Program).Assembly.GetTypes().Single(t => t.IsAssignableTo(typeof(IDesignTimeDbContextFactory<AnyShopDbContext>)));
        await using var db = ((IDesignTimeDbContextFactory<AnyShopDbContext>)Activator.CreateInstance(designTime)!).CreateDbContext([]);
        db.Database.SetConnectionString(database.ConnectionString);
        await db.Database.MigrateAsync(migration);
    }
}
