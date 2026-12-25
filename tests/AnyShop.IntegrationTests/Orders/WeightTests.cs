using System.Net;
using System.Text.Json;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Accounting.Application.Books;
using AnyShop.Modules.Catalog.Application.Import;
using AnyShop.Modules.Catalog.Application.Products;
using AnyShop.Modules.Catalog.Application.ProductTypes;
using AnyShop.Modules.Inventory.Application.Counts;
using AnyShop.Modules.Inventory.Application.Suppliers;
using AnyShop.Modules.Inventory.Application.Transfers.GetTransfers;
using AnyShop.Modules.Orders.Application;
using AnyShop.Modules.Orders.Application.CounterSales.ScanCode;
using AnyShop.Modules.Orders.Application.Online.QuoteCart;
using AnyShop.Modules.Orders.Application.Orders.GetOrder;
using AnyShop.Modules.Orders.Application.Tabs;

namespace AnyShop.IntegrationTests.Orders;

/// <summary>Goods that are sold by the kilogram, the meter or the liter (rule 2.4).</summary>
public sealed class WeightTests : IAsyncLifetime
{
    private Shop _shop = null!;
    private Guid _apples;

    public async ValueTask InitializeAsync()
    {
        _shop = await Shop.StartAsync();
        var type = await _shop.AddTypeAsync("fruit", new { name = "Fruit", unit = "Kilogram", taxRate = 8, attributes = Array.Empty<object>() });
        var made = await _shop.PostAsync("/api/products", new { productTypeId = type.Id, name = "Apples", sku = "00042", price = 45_000 });
        Assert.True(made.Status == HttpStatusCode.Created, made.Body);
        _apples = made.Read<ProductResponse>().Variants.Single().Id;
    }

    public ValueTask DisposeAsync() => _shop.DisposeAsync();

    [Fact]
    public async Task Stock_money_and_books_agree_to_the_gram()
    {
        Assert.Equal(HttpStatusCode.Created, (await _shop.ReceiveAsync(_apples, 12.5m, 30_000)).Status);
        // 0.355 × 45,000 = 15,975.
        var sold = await _shop.SellAsync(Guid.NewGuid(), 15_975, (_apples, 0.355m));
        Assert.True(sold.Status == HttpStatusCode.Created, sold.Body);
        var order = sold.Read<OrderResponse>();
        Assert.Equal((0.355m, "Kilogram"), (order.Lines[0].Quantity, order.Lines[0].Unit.ToString()));
        Assert.Equal(12.145m, await StockAsync());

        // Three parts that do not divide evenly, and together exactly the price.
        foreach (var part in new[] { 0.1m, 0.1m, 0.155m })
        {
            Assert.Equal(HttpStatusCode.Created, (await _shop.ReturnPartAsync(order, part)).Status);
        }

        Assert.Equal(15_975, (await _shop.GetOrderAsync(order.Id)).Refunds.Sum(r => r.Amount));
        Assert.Equal(12.5m, await StockAsync());
        Assert.NotEqual(HttpStatusCode.Created, (await _shop.ReturnPartAsync(order, 0.001m)).Status);
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task Nobody_divides_a_gram_or_a_book()
    {
        var book = await _shop.AddBookAsync(stock: 5);
        await _shop.ReceiveAsync(_apples, 5, 1);
        foreach (var (variant, quantity) in new[] { (_apples, 0.3555m), (_apples, 0m), (_apples, -0.5m), (book, 0.5m) })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await _shop.SellAsync(Guid.NewGuid(), 1, (variant, quantity))).Status);
            Assert.Equal(HttpStatusCode.BadRequest, (await _shop.ReceiveAsync(variant, quantity, 1)).Status);
        }

        var body = new { id = Guid.NewGuid(), locationId = _shop.LocationId, reason = "Damaged", lines = new[] { new { variantId = book, quantity = 0.5 } } };
        Assert.Equal(HttpStatusCode.BadRequest, (await _shop.PostAsync("/api/stock-write-offs", body)).Status);
        var order = (await _shop.SellAsync(Guid.NewGuid(), 160_000, (book, 2))).Read<OrderResponse>();
        Assert.Equal(HttpStatusCode.BadRequest, (await _shop.ReturnPartAsync(order, 0.5m)).Status);
        await _shop.CheckBooksAsync();
    }

    /// <summary>2 1 | 0 0 0 4 2 | 0 1 2 5 0 | check digit.</summary>
    [Fact]
    public async Task The_label_of_a_scale_says_what_it_is_and_how_much()
    {
        const string Label = "2100042012509";
        Assert.Equal(HttpStatusCode.NotFound, (await ScanAsync(Label)).Status);
        await _shop.SetAsync("scale-labels", "21");
        var scan = (await ScanAsync(Label)).Read<ScanResponse>();
        Assert.Equal((_apples, 1.25m), (scan.VariantId, scan.Quantity));
        // A wrong check digit, no weight, and the label of another shop.
        foreach (var wrong in new[] { "2100042012500", "2100042000001", "2200042012506" })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await ScanAsync(wrong)).Status);
        }

        // Five digits that belong to a book.
        var book = await _shop.AddBookAsync();
        await _shop.Database.ExecuteAsync($"UPDATE variants SET sku = '00043' WHERE id = '{book}'");
        Assert.Equal("not_by_weight", (await ScanAsync("2100043012508")).ErrorCode);
        Assert.Null((await ScanAsync("00042")).Read<ScanResponse>().Quantity);
    }

    [Fact]
    public async Task Customers_of_the_web_shop_buy_a_part_of_a_kilogram()
    {
        await _shop.OpenWebShopAsync();
        await _shop.ReceiveAsync(_apples, 2, 30_000);
        var product = (await _shop.GetAsync<List<ProductResponse>>("/api/products")).Single(p => p.Name == "Apples");
        Assert.Equal(HttpStatusCode.OK, (await _shop.Owner.SendAsync(HttpMethod.Put, $"/api/products/{product.Id}", new { name = "Apples", isOnline = true })).Status);
        var shown = await _shop.GetAsync<JsonElement>($"/api/web-shop/products/{product.Slug}");
        Assert.Equal(("Kilogram", "2"), (shown.GetProperty("unit").GetString(), shown.GetProperty("variants")[0].GetProperty("available").GetString()![..1]));
        var cart = await _shop.PostAsync("/api/web-shop/cart", new { lines = new[] { new { variantId = _apples, quantity = 0.25 } }, delivery = "Pickup" });
        Assert.True(cart.Status == HttpStatusCode.OK, cart.Body);
        Assert.Equal((11_250, "Kilogram"), cart.Read<CartResponse>().Lines.Single() is var line ? (line.LineTotal, line.Unit.ToString()) : default);
    }

    /// <summary>Ten pieces must not become ten kilograms.</summary>
    [Fact]
    public async Task What_it_is_sold_by_cannot_change_once_there_was_stock()
    {
        var change = new Change("productTypes", "fruit", new { name = "Fruit", unit = "Meter", attributes = Array.Empty<object>() });
        await _shop.Owner.PublishAsync(change);
        await _shop.ReceiveAsync(_apples, 1.5m, 1);
        var draft = await _shop.Owner.CreateDraftAsync(new Change("productTypes", "fruit", new { name = "Fruit", attributes = Array.Empty<object>() }));
        Assert.Contains("what they are sold by cannot change", Assert.Single(draft.Problems).Message);
    }

    /// <summary>In half of the world 1.000 is a thousand. One book instead of a thousand would be worse than an error.</summary>
    [Theory]
    [InlineData("1.000")]
    [InlineData("1,000")]
    [InlineData("0.5")]
    public async Task Nothing_takes_a_strange_number_of_pieces(string quantity)
    {
        var book = await _shop.AddBookAsync(stock: 2000);
        var order = await _shop.SellOkAsync(book, 2, 160_000);
        var (id, elsewhere, supplier) = (Guid.NewGuid(), await _shop.AddLocationAsync(), await AddSupplierAsync());
        var line = new[] { new { variantId = book, quantity } };
        var count = await CountAsync(book);
        var coffee = await _shop.AddCoffeeAsync();
        await _shop.SetAsync("uses-tabs", true);
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync("/api/tabs/rounds", new { id = Guid.NewGuid(), tabId = id, locationId = _shop.LocationId, name = "1", lines = new[] { new { variantId = book, quantity = 2 } } })).Status);
        var tabLine = (await TabAsync()).Lines[0].Id;
        var transfer = await SendAsync(elsewhere, book, 5);
        foreach (var (path, body) in new (string, object)[]
        {
            ("counter-sales", new { id, locationId = _shop.LocationId, expectedTotal = 80_000, lines = line }), ("counter-sales/quote", new { locationId = _shop.LocationId, lines = line }),
            ("goods-receipts", new { id, locationId = _shop.LocationId, lines = new[] { new { variantId = book, quantity, unitCost = 1 } } }),
            ("stock-write-offs", new { id, locationId = _shop.LocationId, reason = "Damaged", lines = line }), ("supplier-returns", new { id, supplierId = supplier, locationId = _shop.LocationId, lines = line }),
            ("stock-transfers", new { id, fromId = _shop.LocationId, toId = elsewhere, lines = line }), ($"stock-transfers/{transfer.Id}/receive", new { arrived = new[] { new { lineId = transfer.Lines[0].Id, quantity } } }),
            ("returns/quote", new { orderId = order.Id, lines = new[] { new { orderLineId = order.Lines[0].Id, quantity, condition = "Resellable" } } }),
            ("tabs/rounds", new { id, tabId = id, locationId = _shop.LocationId, name = "1", lines = line }), ($"tabs/{id}/cancel-line", new { lineId = tabLine, quantity, open = 2, reason = "Mistake" }),
        })
        {
            var reply = await _shop.PostAsync($"/api/{path}", body);
            Assert.True(reply.Status == HttpStatusCode.BadRequest, $"{path}: {reply.Status} {reply.Body}");
        }

        foreach (var (path, body) in new (string, object)[]
        {
            ($"stock-counts/{count}/lines", new { lines = new[] { new { variantId = book, counted = quantity } } }), ("recipes", new { variantId = coffee, items = new[] { new { ingredientId = book, amount = quantity } } }),
        })
        {
            var reply = await _shop.Owner.SendAsync(HttpMethod.Put, $"/api/{path}", body);
            Assert.True(reply.Status == HttpStatusCode.BadRequest, $"{path}: {reply.Status} {reply.Body}");
        }

        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task Parts_of_a_kilogram_travel_are_counted_and_go_back_to_the_supplier()
    {
        await _shop.ReceiveAsync(_apples, 10, 30_000);
        var transfer = await SendAsync(await _shop.AddLocationAsync(), _apples, 0.5m);
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync($"/api/stock-transfers/{transfer.Id}/receive", new { arrived = new[] { new { lineId = transfer.Lines[0].Id, quantity = "0.3" } } })).Status);
        Assert.Equal((9.8m, 1), (await StockAsync(), await _shop.CountAsync("stock_movements", "reason = 'WriteOff' AND quantity = -0.2")));

        var sentBack = await _shop.PostAsync("/api/supplier-returns", new { id = Guid.NewGuid(), supplierId = await AddSupplierAsync(), locationId = _shop.LocationId, lines = new[] { new { variantId = _apples, quantity = 1.255 } } });
        Assert.True(sentBack.Status == HttpStatusCode.NoContent, sentBack.Body);
        var count = await CountAsync(_apples);
        Assert.Equal(HttpStatusCode.OK, (await _shop.Owner.SendAsync(HttpMethod.Put, $"/api/stock-counts/{count}/lines", new { lines = new[] { new { variantId = _apples, counted = "8.240" } } })).Status);
        Assert.Equal(HttpStatusCode.OK, (await _shop.PostAsync($"/api/stock-counts/{count}/post", new { })).Status);
        // With the 0.3 at the other location.
        Assert.Equal(8.54m, await StockAsync());
        await _shop.CheckBooksAsync();

        // The accountant sees what the numbers count, and nobody adds books and kilograms.
        var sheet = await StockSheetAsync();
        Assert.Equal(8.54m, sheet.Totals[5].Number);
        await _shop.AddBookAsync(stock: 5);
        sheet = await StockSheetAsync();
        Assert.Null(sheet.Totals[5].Number);
        Assert.Equal(["kg", "piece"], sheet.Rows.Select(r => r.Cells[2].Text).Order());
        Assert.NotNull(sheet.Totals[^1].Number);
    }

    [Fact]
    public async Task A_table_pays_for_fish_by_its_weight()
    {
        await _shop.ReceiveAsync(_apples, 10, 30_000);
        await _shop.SetAsync("uses-tabs", true);
        var table = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync("/api/tabs/rounds", new
        {
            id = Guid.NewGuid(), tabId = table, locationId = _shop.LocationId, name = "1", lines = new[] { new { variantId = _apples, quantity = "0.355" }, new { variantId = _apples, quantity = "1.9" } },
        })).Status);
        var lines = (await TabAsync()).Lines;
        Assert.Equal(["Kilogram", "Kilogram"], lines.Select(l => l.Unit.ToString()));
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync($"/api/tabs/{table}/cancel-line", new { lineId = lines[1].Id, quantity = "1.9", open = "1.9", reason = "Mistake" })).Status);
        var paid = await _shop.PostAsync("/api/counter-sales", new { id = Guid.NewGuid(), tabId = table, locationId = _shop.LocationId, expectedTotal = 15_975, lines = new[] { new { variantId = _apples, quantity = "0.355", tabLineId = lines[0].Id } } });
        Assert.True(paid.Status == HttpStatusCode.Created, paid.Body);
        Assert.Equal(9.645m, await StockAsync());
        await _shop.CheckBooksAsync();
    }

    [Fact]
    public async Task Apples_are_exchanged_and_sold_without_a_connection()
    {
        await _shop.ReceiveAsync(_apples, 10, 30_000);
        var order = (await _shop.SellAsync(Guid.NewGuid(), 45_000, (_apples, 1))).Read<OrderResponse>();
        // 0.5 come back and 0.755 go out: 33,975 - 22,500.
        var exchange = await _shop.PostAsync("/api/exchanges", new
        {
            id = Guid.NewGuid(), orderId = order.Id, expectedDifference = 11_475, lines = new[] { new { variantId = _apples, quantity = "0.755" } },
            returnedLines = new[] { new { orderLineId = order.Lines[0].Id, quantity = "0.5", condition = "Resellable" } },
        });
        Assert.True(exchange.Status == HttpStatusCode.Created, exchange.Body);
        Assert.Equal(8.745m, await StockAsync());
        await _shop.CheckBooksAsync();
    }

    /// <summary>A currency without decimals says nothing about kilograms.</summary>
    [Theory]
    [InlineData("0.355", 0.355)]
    [InlineData("\"0,355\"", 0.355)]
    [InlineData("\"12,5\"", 12.5)]
    [InlineData("1.25", 1.25)]
    [InlineData("1500", 1500d)]
    [InlineData("1.500", null)]
    [InlineData("\"1,500\"", null)]
    public async Task A_file_says_how_many_kilograms_there_are(string cell, double? expected)
    {
        var type = (await _shop.GetAsync<List<ProductTypeResponse>>("/api/product-types")).Single(t => t.Name == "Fruit").Id;
        var file = System.Text.Encoding.UTF8.GetBytes($"Name,SKU,Price,Cost,Stock\nPears,PEAR,50000,30000,{cell}\n");
        var preview = await _shop.PostAsync("/api/products/import/preview", new { file, productTypeId = type, locationId = _shop.LocationId });
        Assert.True(preview.Status == HttpStatusCode.OK, preview.Body);
        var look = preview.Read<ImportPreview>();
        Assert.Equal(expected is null ? 1 : 0, look.ProblemCount);
        if (expected is not null)
        {
            var reply = await _shop.PostAsync("/api/products/import", new { id = Guid.NewGuid(), file, fileName = "a.csv", productTypeId = type, locationId = _shop.LocationId, expected = look.Fingerprint });
            Assert.True(reply.Status == HttpStatusCode.OK, reply.Body);
            var pears = (await _shop.GetAsync<List<ProductResponse>>("/api/products")).Single(p => p.Name == "Pears").Variants[0].Id;
            Assert.Equal((decimal)expected, await _shop.OnHandAsync(pears));
        }
    }

    /// <summary>The same file is a test of a till without a connection.</summary>
    [Fact]
    public void Server_and_till_read_the_same_labels()
    {
        var cases = JsonSerializer.Deserialize<List<LabelCase>>(File.ReadAllText(Path.Combine(Shop.RepositoryFolder, "tests", "scale-labels.json")), ShopFactory.Json)!;
        Assert.True(cases.Count > 10);
        Assert.All(cases, c => Assert.Equal((c.Product, c.Quantity), ScaleLabel.Read(c.Code, c.Prefix) is { } label ? (label.Product, label.Kilograms) : (null, null)));
    }

    private sealed record LabelCase(string Code, string Prefix, string? Product, decimal? Quantity);

    private async Task<Guid> AddSupplierAsync() => (await _shop.PostAsync("/api/suppliers", new { name = $"Farm {Guid.NewGuid():N}" })).Read<SupplierResponse>().Id;

    private async Task<Guid> CountAsync(Guid variantId) =>
        (await _shop.PostAsync("/api/stock-counts", new { id = Guid.NewGuid(), locationId = _shop.LocationId, variantIds = new[] { variantId } })).Read<CountResponse>().Id;

    private async Task<TabResponse> TabAsync() => Assert.Single(await _shop.GetAsync<List<TabResponse>>($"/api/tabs?locationId={_shop.LocationId}"));

    private async Task<TransferResponse> SendAsync(Guid toId, Guid variantId, decimal quantity)
    {
        var id = Guid.NewGuid();
        var reply = await _shop.PostAsync("/api/stock-transfers", new { id, fromId = _shop.LocationId, toId, lines = new[] { new { variantId, quantity } } });
        Assert.True(reply.Status == HttpStatusCode.Created, reply.Body);
        return (await _shop.GetAsync<List<TransferResponse>>("/api/stock-transfers")).Single(t => t.Id == id);
    }

    private async Task<SheetResponse> StockSheetAsync() => (await _shop.GetAsync<BooksResponse>("/api/books?pack=international")).Sheets.Single(s => s.Title == "Stock by product");

    private Task<Reply> ScanAsync(string code) => _shop.Owner.SendAsync(HttpMethod.Get, $"/api/counter-sales/scan?locationId={_shop.LocationId}&code={code}");

    private Task<decimal> StockAsync() => _shop.OnHandAsync(_apples);
}
