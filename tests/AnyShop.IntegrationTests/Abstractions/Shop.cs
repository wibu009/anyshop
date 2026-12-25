using AnyShop.Common.Application.Outbox;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AnyShop.Common.Application.Access;
using AnyShop.Modules.Catalog.Application.ProductTypes;
using AnyShop.Modules.Catalog.Application.Products;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Identity.Application.Roles;
using AnyShop.Modules.Identity.Application.Security;
using AnyShop.Modules.Identity.Application.Staff;
using AnyShop.Modules.Inventory.Application.Locations.GetLocations;
using AnyShop.Modules.Inventory.Application.Stock.GetStockLevels;
using AnyShop.Modules.Orders.Application.Orders.GetOrder;
using AnyShop.Modules.Payments.Application.CashShifts;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.IntegrationTests.Abstractions;

public sealed record Reply(HttpStatusCode Status, string Body)
{
    public string? ErrorCode => JsonDocument.Parse(Body).RootElement.TryGetProperty("code", out var code) ? code.GetString() : null;
    public T Read<T>() => JsonSerializer.Deserialize<T>(Body, ShopFactory.Json)!;
}

public sealed record StaffMember(StaffResponse Account, string Password, HttpClient Client);

/// <summary>One running shop with its own database and a signed-in owner, shared by the tests of one class.</summary>
public sealed class Shop : IAsyncLifetime
{
    private ProductTypeResponse _bookType = null!;
    private Dictionary<string, string> _settings = [];
    private Func<string, HttpMessageHandler>? _ai;

    public TestDatabase Database { get; private set; } = null!;
    public ShopFactory Factory { get; private set; } = null!;
    public HttpClient Owner { get; private set; } = null!;
    public Guid LocationId { get; private set; }

    /// <summary>The cash shift that is open from the start.</summary>
    public Guid ShiftId { get; private set; }

    /// <summary>For tests that change settings or shifts, which the tests of one class would otherwise share.</summary>
    /// <param name="settings">Settings of the server, such as the address of a payment gateway.</param>
    public static async Task<Shop> StartAsync(Dictionary<string, string>? settings = null, Func<string, HttpMessageHandler>? ai = null)
    {
        var shop = new Shop { _settings = settings ?? [], _ai = ai };
        await shop.InitializeAsync();
        return shop;
    }

    public async ValueTask InitializeAsync()
    {
        Database = await TestDatabase.CreateAsync();
        Factory = new ShopFactory(Database.ConnectionString) { Settings = _settings, Ai = _ai };
        Owner = await Factory.SignInAsync();
        LocationId = (await GetAsync<List<LocationResponse>>("/api/locations")).Single().Id;
        ShiftId = await OpenShiftAsync("Main", 1_000_000);
        _bookType = await AddTypeAsync("book", new
        {
            name = "Book", attributes = new[] { new { key = "a1", name = "Author", kind = "Text", required = true } },
        });
    }

    /// <summary>The end of a business day of a shop that never changed its time zone.</summary>
    public static DateTimeOffset EndAfter(DateTimeOffset moment, int days) =>
        new BusinessCalendar(TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh"), 0).EndAfter(moment, days);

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

    /// <summary>Adds something that is made when somebody orders it. Returns the ID of its variant.</summary>
    public async Task<Guid> AddCoffeeAsync(decimal price = 30_000)
    {
        var type = (await GetAsync<List<ProductTypeResponse>>("/api/product-types")).SingleOrDefault(t => t.Key == "drink")
            ?? await AddTypeAsync("drink", new { name = "Drink", trackingMode = "None", attributes = Array.Empty<object>() });
        var reply = await PostAsync("/api/products", new { productTypeId = type.Id, name = "Coffee", sku = $"C-{Guid.NewGuid():N}", price });
        Assert.True(reply.Status == HttpStatusCode.Created, reply.Body);
        return reply.Read<ProductResponse>().Variants.Single().Id;
    }

    /// <summary>Something that nobody sells, only used to make other things. Returns the ID of its variant.</summary>
    public async Task<Guid> AddIngredientAsync(string name)
    {
        var type = (await GetAsync<List<ProductTypeResponse>>("/api/product-types")).SingleOrDefault(t => t.Key == "ingredient")
            ?? await AddTypeAsync("ingredient", new { name = "Ingredient", isIngredient = true, attributes = Array.Empty<object>() });
        var reply = await PostAsync("/api/products", new { productTypeId = type.Id, name, sku = $"I-{Guid.NewGuid():N}", price = 0 });
        Assert.True(reply.Status == HttpStatusCode.Created, reply.Body);
        return reply.Read<ProductResponse>().Variants.Single().Id;
    }

    /// <summary>A drink with sugar that has to be chosen, and toppings. Returns the ID of its variant.</summary>
    public async Task<Guid> AddTeaAsync(decimal price = 30_000, string mode = "None")
    {
        var type = await AddTypeAsync($"tea-{mode.ToLowerInvariant()}", new
        {
            name = $"Tea {mode}", trackingMode = mode, attributes = Array.Empty<object>(),
            extras = new object[]
            {
                new { key = "sugar", name = "Sugar", required = true, items = new[] { new { key = "less", name = "Less", price = 0 }, new { key = "full", name = "Full", price = 0 } } },
                new { key = "topping", name = "Topping", most = 2, items = new[] { new { key = "pearls", name = "Pearls", price = 5_000 }, new { key = "jelly", name = "Jelly", price = 7_000 }, new { key = "cream", name = "Cream", price = 9_000 } } },
            },
        });
        var reply = await PostAsync("/api/products", new { productTypeId = type.Id, name = "Milk tea", sku = $"T-{Guid.NewGuid():N}", price });
        Assert.True(reply.Status == HttpStatusCode.Created, reply.Body);
        return reply.Read<ProductResponse>().Variants.Single().Id;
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
            id, orderId = order.Id,
            lines = (orderLineIds.Length > 0 ? orderLineIds : [.. order.Lines.Select(l => l.Id)]).Select(lineId => new
            {
                orderLineId = lineId, quantity = order.Lines.SingleOrDefault(l => l.Id == lineId)?.Quantity ?? 1, condition = "Resellable",
            }),
        });

    /// <summary>Part of one line.</summary>
    public Task<Reply> ReturnPartAsync(OrderResponse order, decimal quantity, int line = 0, string condition = "Resellable") =>
        PostAsync("/api/returns", new
        {
            id = Guid.NewGuid(), orderId = order.Id, lines = new[] { new { orderLineId = order.Lines[line].Id, quantity, condition } },
        });

    public async Task<Guid> OpenShiftAsync(string register, decimal openingFloat)
    {
        var id = Guid.NewGuid();
        var reply = await PostAsync("/api/cash-shifts", new { id, locationId = LocationId, register, openingFloat });
        Assert.True(reply.Status == HttpStatusCode.Created, reply.Body);
        return id;
    }

    public Task<CashShiftResponse> GetShiftAsync(Guid? id = null) => GetAsync<CashShiftResponse>($"/api/cash-shifts/{id ?? ShiftId}");

    /// <summary>A new member of staff with a role of their own, signed in and with their own password.</summary>
    /// <param name="locationId">Where they work. The location of the shop by default.</param>
    public async Task<StaffMember> AddStaffAsync(
        Permission[] permissions, decimal maxDiscountPercent = 0, decimal? maxRefund = null, Guid? locationId = null)
    {
        const string FirstPassword = "first-password";
        const string OwnPassword = "my-own-password";
        var name = Guid.NewGuid().ToString("N");
        await Owner.ConfirmAsync();
        var role = await PostAsync("/api/roles", new { name, permissions, maxDiscountPercent, maxRefund });
        Assert.True(role.Status == HttpStatusCode.Created, role.Body);
        var staff = await PostAsync("/api/staff", new
        {
            email = $"{name}@example.test", name, password = FirstPassword, roleId = role.Read<RoleResponse>().Id, locationIds = new[] { locationId ?? LocationId },
        });
        Assert.True(staff.Status == HttpStatusCode.Created, staff.Body);

        var client = Factory.CreateBrowser();
        await client.SignInAsync($"{name}@example.test", FirstPassword);
        await client.ConfirmAsync(FirstPassword);
        var changed = await client.SendAsync(HttpMethod.Put, "/api/auth/password", new { password = OwnPassword });
        Assert.True(changed.Status == HttpStatusCode.OK, changed.Body);
        return new StaffMember(staff.Read<StaffResponse>(), OwnPassword, client);
    }

    public async Task<Guid> AddLocationAsync()
    {
        var id = Guid.NewGuid();
        await Database.ExecuteAsync($"INSERT INTO locations (id, name) VALUES ('{id}', 'Shop {id:N}')");
        return id;
    }

    /// <summary>Does now what the background worker does every few seconds.</summary>
    public async Task RunWorkerAsync()
    {
        for (var hasMore = true; hasMore;)
        {
            await using var scope = Factory.Services.CreateAsyncScope();
            hasMore = await scope.ServiceProvider.GetRequiredService<ISecurityWorker>().SendNextMessageAsync(CancellationToken.None);
        }

        await using (var scope = Factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<ISecurityWorker>().ApplyDueChangesAsync(CancellationToken.None);
            await scope.ServiceProvider.GetRequiredService<ISecurityWorker>().ForgetOldSessionsAsync(CancellationToken.None);
        }
    }

    /// <summary>Does the calls to the outside that are due.</summary>
    public async Task RunOutboxAsync()
    {
        for (var hasMore = true; hasMore;)
        {
            await using var scope = Factory.Services.CreateAsyncScope();
            hasMore = await scope.ServiceProvider.GetRequiredService<IOutboxProcessor>().ProcessNextAsync(CancellationToken.None);
        }
    }

    /// <summary>The same check that runs after a restore: stock, reservations, orders and refunds add up.</summary>
    public async Task CheckBooksAsync() =>
        await Database.ExecuteAsync(await File.ReadAllTextAsync(Path.Combine(RepositoryFolder, "ops", "check.sql")));

    public static string RepositoryFolder
    {
        get
        {
            var folder = new DirectoryInfo(AppContext.BaseDirectory);
            while (!File.Exists(Path.Combine(folder.FullName, "ops", "check.sql")))
            {
                folder = folder.Parent ?? throw new InvalidOperationException("ops/check.sql was not found.");
            }

            return folder.FullName;
        }
    }

    public Task SetAsync(string setting, object value) => Owner.PublishAsync(new Change("settings", setting, new { value }));

    /// <summary>Adds a phone with a serial number on every piece. Returns the ID of its variant.</summary>
    public async Task<Guid> AddPhoneAsync(decimal price = 5_000_000, params string[] serials)
    {
        var types = await GetAsync<List<ProductTypeResponse>>("/api/product-types");
        var type = types.SingleOrDefault(t => t.Key == "phone")
            ?? await AddTypeAsync("phone", new { name = "Phone", trackingMode = "Serial", attributes = Array.Empty<object>() });
        var reply = await PostAsync("/api/products", new { productTypeId = type.Id, name = "Pixel", sku = $"PH-{Guid.NewGuid():N}", price });
        Assert.True(reply.Status == HttpStatusCode.Created, reply.Body);
        var variantId = reply.Read<ProductResponse>().Variants.Single().Id;
        if (serials.Length > 0)
        {
            Assert.Equal(HttpStatusCode.Created, (await ReceiveSerialsAsync(variantId, 3_000_000, serials)).Status);
        }

        return variantId;
    }

    public Task<Reply> ReceiveSerialsAsync(Guid variantId, decimal unitCost, params string[] serials) =>
        PostAsync("/api/goods-receipts", new { id = Guid.NewGuid(), locationId = LocationId, lines = new[] { new { variantId, unitCost, serials } } });

    public Task<Reply> SellSerialAsync(Guid variantId, string serial, decimal total) =>
        PostAsync("/api/counter-sales", new
        {
            id = Guid.NewGuid(), locationId = LocationId, expectedTotal = total, lines = new[] { new { variantId, serial } },
        });

    public Task<OrderResponse> GetOrderAsync(Guid id) => GetAsync<OrderResponse>($"/api/orders/{id}");

    public async Task<decimal> OnHandAsync(Guid variantId) =>
        (await GetAsync<List<StockLevelResponse>>("/api/stock-levels")).Where(l => l.VariantId == variantId).Sum(l => l.OnHand);

    public async Task<VariantResponse> GetVariantAsync(Guid variantId) =>
        (await GetAsync<List<ProductResponse>>("/api/products")).SelectMany(p => p.Variants).Single(v => v.Id == variantId);

    public Task<long> CountAsync(string table, string where = "true") =>
        Database.QueryAsync<long>($"SELECT count(*) FROM {table} WHERE {where}");
}
