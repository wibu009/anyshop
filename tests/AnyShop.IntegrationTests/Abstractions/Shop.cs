using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AnyShop.Modules.Catalog.Application.ProductTypes;
using AnyShop.Modules.Catalog.Application.Products;
using AnyShop.Modules.Inventory.Application.Locations.GetLocations;
using AnyShop.Modules.Inventory.Application.Stock.GetStockLevels;
using AnyShop.Modules.Orders.Application.Orders.GetOrder;

namespace AnyShop.IntegrationTests.Abstractions;

public sealed record Reply(HttpStatusCode Status, string Body)
{
    public string? ErrorCode => JsonDocument.Parse(Body).RootElement.TryGetProperty("code", out var code) ? code.GetString() : null;
    public T Read<T>() => JsonSerializer.Deserialize<T>(Body, ShopFactory.Json)!;
}

/// <summary>One running shop with its own database and a signed-in owner, shared by the tests of one class.</summary>
public sealed class Shop : IAsyncLifetime
{
    private ProductTypeResponse _bookType = null!;

    public TestDatabase Database { get; private set; } = null!;
    public ShopFactory Factory { get; private set; } = null!;
    public HttpClient Owner { get; private set; } = null!;
    public Guid LocationId { get; private set; }

    public async ValueTask InitializeAsync()
    {
        Database = await TestDatabase.CreateAsync();
        Factory = new ShopFactory(Database.ConnectionString);
        Owner = await Factory.SignInAsync();
        LocationId = (await GetAsync<List<LocationResponse>>("/api/locations")).Single().Id;
        _bookType = await AddTypeAsync("book", new
        {
            name = "Book", attributes = new[] { new { key = "a1", name = "Author", kind = "Text", required = true } },
        });
    }

    public async ValueTask DisposeAsync()
    {
        await Factory.DisposeAsync();
        await Database.DisposeAsync();
    }

    public async Task<T> GetAsync<T>(string path) => (await Owner.GetFromJsonAsync<T>(path, ShopFactory.Json))!;

    public async Task<Reply> PostAsync(string path, object body)
    {
        using var response = await Owner.PostAsJsonAsync(path, body, ShopFactory.Json);
        return new Reply(response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    /// <summary>Publishes a product type the way an owner does: draft, approve, publish.</summary>
    public async Task<ProductTypeResponse> AddTypeAsync(string key, object value)
    {
        await Owner.PublishAsync(new Change("productTypes", key, value));
        return (await GetAsync<List<ProductTypeResponse>>("/api/product-types")).Single(t => t.Key == key);
    }

    public async Task ChangePriceAsync(Guid variantId, decimal price) =>
        (await Owner.PutAsJsonAsync($"/api/variants/{variantId}/price", new { price }, ShopFactory.Json)).EnsureSuccessStatusCode();

    /// <summary>Adds a book, and stock if a quantity is given. Returns the ID of its variant.</summary>
    public async Task<Guid> AddBookAsync(decimal price = 80_000, decimal stock = 0, decimal unitCost = 50_000)
    {
        var reply = await PostAsync("/api/products", new
        {
            productTypeId = _bookType.Id, name = "Dune", sku = $"B-{Guid.NewGuid():N}", price,
            attributes = new { a1 = "Frank Herbert" },
        });
        Assert.Equal(HttpStatusCode.Created, reply.Status);
        var variantId = reply.Read<ProductResponse>().Variants.Single().Id;
        if (stock > 0)
        {
            Assert.Equal(HttpStatusCode.Created, (await ReceiveAsync(variantId, stock, unitCost)).Status);
        }

        return variantId;
    }

    public Task<Reply> ReceiveAsync(Guid variantId, decimal quantity, decimal unitCost, Guid? id = null, Guid? locationId = null) =>
        PostAsync("/api/goods-receipts", new
        {
            id = id ?? Guid.NewGuid(), locationId = locationId ?? LocationId, lines = new[] { new { variantId, quantity, unitCost } },
        });

    public Task<Reply> SellAsync(Guid id, decimal expectedTotal, params (Guid VariantId, decimal Quantity)[] lines) =>
        PostAsync("/api/counter-sales", new
        {
            id, locationId = LocationId, expectedTotal, lines = lines.Select(l => new { l.VariantId, l.Quantity }),
        });

    public async Task<OrderResponse> SellOkAsync(Guid variantId, decimal quantity = 1, decimal total = 80_000)
    {
        var reply = await SellAsync(Guid.NewGuid(), total, (variantId, quantity));
        Assert.True(reply.Status == HttpStatusCode.Created, reply.Body);
        return reply.Read<OrderResponse>();
    }

    public Task<Reply> ReturnAsync(Guid id, OrderResponse order, params Guid[] orderLineIds) =>
        PostAsync("/api/returns", new
        {
            id, orderId = order.Id, orderLineIds = orderLineIds.Length > 0 ? orderLineIds : [.. order.Lines.Select(l => l.Id)],
        });

    public Task<OrderResponse> GetOrderAsync(Guid id) => GetAsync<OrderResponse>($"/api/orders/{id}");

    public async Task<decimal> OnHandAsync(Guid variantId) =>
        (await GetAsync<List<StockLevelResponse>>("/api/stock-levels")).Where(l => l.VariantId == variantId).Sum(l => l.OnHand);

    public async Task<VariantResponse> GetVariantAsync(Guid variantId) =>
        (await GetAsync<List<ProductResponse>>("/api/products")).SelectMany(p => p.Variants).Single(v => v.Id == variantId);

    public Task<long> CountAsync(string table, string where = "true") =>
        Database.QueryAsync<long>($"SELECT count(*) FROM {table} WHERE {where}");
}
