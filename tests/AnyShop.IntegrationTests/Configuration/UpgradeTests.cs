using System.Net;
using AnyShop.Common.Infrastructure.Data;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Catalog.Application.Products;
using AnyShop.Modules.Configuration.Application.Versions.GetConfiguration;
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

    private static async Task MigrateToAsync(TestDatabase database, string migration)
    {
        var designTime = typeof(Program).Assembly.GetTypes().Single(t => t.IsAssignableTo(typeof(IDesignTimeDbContextFactory<AnyShopDbContext>)));
        await using var db = ((IDesignTimeDbContextFactory<AnyShopDbContext>)Activator.CreateInstance(designTime)!).CreateDbContext([]);
        db.Database.SetConnectionString(database.ConnectionString);
        await db.Database.MigrateAsync(migration);
    }
}
