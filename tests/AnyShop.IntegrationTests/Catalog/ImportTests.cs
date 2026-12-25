using System.IO.Compression;
using System.Net;
using System.Text;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Spreadsheets;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Catalog.Application.Categories;
using AnyShop.Modules.Catalog.Application.Import;
using AnyShop.Modules.Catalog.Application.Products;
using AnyShop.Modules.Catalog.Application.Shop.GetShopCategories;
using AnyShop.Modules.Catalog.Application.Shop.GetShopProducts;
using AnyShop.Modules.Inventory.Application.Reports.GetStockReport;

namespace AnyShop.IntegrationTests.Catalog;

/// <summary>The milestone 24 acceptance check: a shop brings its products from a file, sees every mistake, and imports nothing twice.</summary>
public sealed partial class ImportTests : IAsyncLifetime
{
    private Shop _shop = null!;

    public async ValueTask InitializeAsync()
    {
        _shop = await Shop.StartAsync();
        await _shop.AddTypeAsync("tee", new
        {
            name = "Tee", options = new[] { new { key = "size", name = "Size", values = new[] { "S", "M", "L" } }, new { key = "color", name = "Color", values = Array.Empty<string>() } },
            attributes = new object[]
            {
                new { key = "fabric", name = "Fabric", kind = "Choice", required = true, choices = new[] { "Cotton", "Linen" } }, new { key = "washable", name = "Washable", kind = "YesNo", required = false },
                new { key = "weight", name = "Weight", kind = "Number", required = false },
            },
        });
    }

    public ValueTask DisposeAsync() => _shop.DisposeAsync();

    [Fact]
    public async Task Five_hundred_products_with_variants_come_from_one_file_and_only_once()
    {
        var file = new StringBuilder("Type;Name;SKU;Barcode;Price;Category;Fabric;Washable;Size;Color;Stock;Cost;In the web shop\n");
        for (var i = 1; i <= 500; i++)
        {
            foreach (var size in new[] { "S", "M" })
            {
                file.AppendLine($"Tee;Áo thun {i};TEE{i};{(size == "S" ? $"89300{i:D4}" : "")};{(i % 2 == 0 ? "120.000" : "99000")};Clothes > {(i % 3 == 0 ? "Summer" : "Winter")};cotton;yes;{size};\"Red; bright\";3;40000;{(i == 7 ? "no" : "yes")}");
            }
        }

        // Some mistakes, each with its line.
        var wrong = file.ToString().Replace("Tee;Áo thun 2;TEE2;893000002;120.000;Clothes > Winter;cotton", "Tee;Áo thun 2;TEE2;893000002;cheap;Clothes > Winter;paper", StringComparison.Ordinal)
            .Replace("Áo thun 9;TEE9;893000009", "Áo thun 9;TEE9;893000008", StringComparison.Ordinal);
        var bad = await PreviewAsync(wrong);
        // The two sizes of one shirt cannot have different fabrics.
        Assert.Equal([(4, "Price"), (4, "Fabric"), (5, "Fabric"), (18, "Barcode")], bad.Problems.Select(p => (p.Line, p.Heading!)).Distinct());
        Assert.Contains("Cotton, Linen", bad.Problems.Single(p => p is { Line: 4, Heading: "Fabric" }).Message);
        Assert.Equal("import_problems", (await ImportAsync(wrong, bad.Fingerprint)).ErrorCode);
        Assert.Equal(0, await _shop.CountAsync("products"));

        var preview = await PreviewAsync(file.ToString());
        Assert.Equal((500, 1000, 0, 0, 1000), (preview.NewProducts, preview.NewVariants, preview.Changes, preview.ProblemCount, preview.StockLines));
        Assert.Equal(["Clothes", "Clothes > Winter", "Clothes > Summer"], preview.NewCategories);
        Assert.Equal("import_changed", (await ImportAsync(file.ToString(), "something else")).ErrorCode);
        var id = Guid.NewGuid();
        var done = await ImportAsync(file.ToString(), preview.Fingerprint, id);
        Assert.True(done.Status == HttpStatusCode.OK, done.Body);
        // The answer got lost.
        Assert.Equal(done.Read<ImportResponse>(), (await ImportAsync(file.ToString(), preview.Fingerprint, id)).Read<ImportResponse>());
        Assert.Equal((500, 1000, 3, 5), (await _shop.CountAsync("products"), await _shop.CountAsync("variants"), await _shop.CountAsync("categories"), await _shop.CountAsync("goods_receipts")));

        // Another day, the same file: everything is there already, and the goods do not count again.
        var again = await PreviewAsync(file.ToString());
        Assert.Equal((0, 0, 0, 500, 0, 1000), (again.NewProducts, again.NewVariants, again.Changes, again.Unchanged, again.EffectCount, again.SkippedStock));
        Assert.Equal(HttpStatusCode.OK, (await ImportAsync(file.ToString(), again.Fingerprint)).Status);
        Assert.Equal(120_000_000, (await _shop.GetAsync<StockReport>("/api/reports/stock")).Value);
        var product = (await ProductsAsync()).Single(p => p.Name == "Áo thun 6");
        Assert.Equal((120_000m, "Red; bright", "Cotton", true, 3m), (product.Variants[0].Price, product.Variants[0].Options["color"], product.Attributes["fabric"]!.ToString(), product.Attributes["washable"]!.GetValue<bool>(),
            await _shop.OnHandAsync(product.Variants[1].Id)));
        await _shop.CheckBooksAsync();

        // Customers find them by category, with everything that is inside of it.
        await _shop.OpenWebShopAsync();
        var shelves = await _shop.GetAsync<List<ShopCategory>>("/api/web-shop/categories");
        Assert.Equal([("Clothes", null, 499), ("Winter", "clothes", 333), ("Summer", "clothes", 166)], shelves.Select(c => (c.Name, c.Parent, c.Products)));
        Assert.Equal((499, 166, 0), (await CountAsync("clothes"), await CountAsync("summer"), await CountAsync("nothing")));

        async Task<int> CountAsync(string category) => (await _shop.GetAsync<ShopProductsResponse>($"/api/web-shop/products?category={category}")).Total;
    }

    [Fact]
    public async Task What_a_piece_weighs_comes_from_the_file_and_an_attribute_with_this_name_stays_one()
    {
        const string File = "Type;Name;SKU;Price;Fabric;Size;Color;Weight;Weight (g)\nTee;Heavy shirt;HEAVY;90000;cotton;S;Red;180;";
        await ImportOkAsync(File + "250\n");
        var product = (await ProductsAsync()).Single(p => p.Name == "Heavy shirt");
        Assert.Equal((250, "180"), (product.Variants.Single().Weight, product.Attributes["weight"]!.ToString()));
        Assert.Contains(await PreviewAsync(File + "300\n") is var changed ? changed.Effects : [], e => e is { What: "Weight", Before: "250", After: "300" });
        Assert.Equal("Weight (g)", Assert.Single((await PreviewAsync(File + "2.5\n")).Problems).Heading);
    }

    [Fact]
    public async Task An_export_comes_back_with_changes()
    {
        await ImportOkAsync("Type,Name,SKU,Price,Fabric,Size,Description\nTee,Basic,B1,100000,Cotton,S,\"Soft, and \"\"light\"\"\"\nTee,Basic,B1,110000,Cotton,M,\nTee,Other,O1,90000,Linen,,");
        var export = await _shop.Owner.GetByteArrayAsync("/api/products/export");
        var rows = SheetReader.Read(export, 100)!;
        Assert.Equal(["Type", "Name", "SKU", "Barcode", "Price", "Weight (g)", "Category", "Description", "In the web shop"], rows[0].Take(9));
        Assert.Superset(new HashSet<string> { "Size", "Color", "Fabric", "Washable", "Weight" }, rows[0].ToHashSet());
        Assert.Equal(["Tee", "Basic", "B1", "", "100000", "", "", "Soft, and \"light\"", "yes"], rows[1].Take(9));
        Assert.Equal(("S", "Cotton"), (rows[1][rows[0].ToList().IndexOf("Size")], rows[1][rows[0].ToList().IndexOf("Fabric")]));
        var same = await PreviewAsync(export);
        Assert.Equal((0, 2, 0), (same.EffectCount, same.Unchanged, same.ProblemCount));

        // Another price, a new size, another fabric, a category, and an empty cell that changes nothing.
        var changed = await PreviewAsync("SKU,Price,Size,Fabric,Category,Description,Weight\nB1,105000,S,linen,Shirts,,0.2\nB1,,M,,,,\nB1,115000,L,,,,\nO1,90000,,,,,");
        Assert.Equal([("Category", "", "Shirts"), ("Fabric", "Cotton", "Linen"), ("Weight", "", "0.2"), ("Price", "100000", "105000"), ("NewVariant", null, "115000")], changed.Effects.Select(e => (e.What, e.Before, e.After)));
        Assert.Equal((0, 1, 1, 1), (changed.NewProducts, changed.NewVariants, changed.Changes, changed.Unchanged));
        await ImportOkAsync("SKU,Price,Size,Fabric,Category,Description,Weight\nB1,105000,S,linen,Shirts,,0.2\nB1,,M,,,,\nB1,115000,L,,,,\nO1,90000,,,,,");
        var basic = (await ProductsAsync()).Single(p => p.Name == "Basic");
        Assert.Equal([105_000m, 110_000m, 115_000m], basic.Variants.Select(v => v.Price));
        Assert.Equal(("Soft, and \"light\"", "Linen"), (basic.Description, basic.Attributes["fabric"]!.ToString()));
        Assert.Equal(1, await _shop.CountAsync("audit_entries", "action = 'price.changed'"));
        Assert.Equal(2, await _shop.CountAsync("audit_entries", "action = 'products.imported'"));

        var template = SheetReader.Read(await _shop.Owner.GetByteArrayAsync("/api/products/export?template=true"), 100)!;
        Assert.Single(template);
        Assert.Contains("Stock", template[0]);
    }

    [Fact]
    public async Task Other_systems_write_files_in_their_own_way()
    {
        var types = await _shop.GetAsync<List<Dictionary<string, object>>>("/api/product-types");
        var tee = Guid.Parse(types.Single(t => t["key"].ToString() == "tee")["id"].ToString()!);
        // A title above the headings, words that the server does not know, tabs, and numbers with commas.
        const string File = "\uFEFFMy old shop\n\nTên hàng\tGiá bán\tSize\tCỡ chữ\tVải\nÁo dài\t1,250,000\tM\tx\tLinen\n";
        var guess = await PreviewAsync(File, type: tee);
        Assert.Equal([("Tên hàng", ""), ("Giá bán", ""), ("Size", "own"), ("Cỡ chữ", ""), ("Vải", "")], guess.Columns.Select(c => (c.Heading, c.Field)));
        Assert.NotEqual(0, guess.ProblemCount);
        var chosen = new Dictionary<int, string> { [0] = "name", [1] = "price", [2] = "own" };
        var missing = await PreviewAsync(File, chosen, tee);
        Assert.Equal((4, "Fabric"), (missing.Problems.Single().Line, missing.Problems.Single().Heading));
        await ImportOkAsync(File.Replace("Vải", "Fabric", StringComparison.Ordinal), new(chosen) { [4] = "own" }, tee);
        var made = Assert.Single(await ProductsAsync());
        Assert.Equal(("AODAI-M", 1_250_000m), (made.Variants[0].Sku, made.Variants[0].Price));

        // Nothing breaks on files that are no files.
        foreach (var broken in new[] { [], Encoding.UTF8.GetBytes("PK nonsense"), [0xC3, 0x28, 0x41], Encoding.UTF8.GetBytes("only one cell"), Bomb(), Workbook("<!DOCTYPE x [<!ENTITY a SYSTEM \"file:///etc/passwd\">]><worksheet/>") })
        {
            var reply = await _shop.PostAsync("/api/products/import/preview", new { file = broken });
            Assert.True(reply.Status == HttpStatusCode.BadRequest, reply.Body);
        }
    }

    [Fact]
    public async Task Mistakes_in_a_file_are_found_before_anything_is_saved()
    {
        await _shop.AddPhoneAsync();
        await ImportOkAsync("Type,Name,SKU,Barcode,Price,Fabric,Size\nTee,Basic,B1,111,100000,Cotton,S");
        foreach (var (line, heading, message) in new[]
        {
            ("Car,Audi,A1,,5,,,,", "Type", "no such product type"), ("Tee,,X1,,5,Cotton,S,,", "Name", "Name is required"), ("Tee,New,N1,,,Cotton,S,,", "Price", "needs a price"),
            ("Tee,New,N1,,-5,Cotton,S,,", "Price", "not a price"), ("Tee,New,N1,111,5,Cotton,S,,", "Barcode", "has this barcode"), ("Tee,New,N1,1 1,5,Cotton,S,,", "Barcode", "no spaces"),
            ("Tee,New,B1-S,,5,Cotton,,,", "Name", ""), ("Tee,New,N1,,5,Cotton,S,2,", "Cost", "one piece cost"), ("Phone,Pixel,P1,,5,,,1,1", "Serial numbers", "own serial number"), ("Phone,Pixel,P1,,5,Cotton,,,", "Fabric", "nothing with this name"),
            ("Tee,New,N1,,5,Cotton,S,-1,1", "Stock", ""),
        })
        {
            var preview = await PreviewAsync($"Type,Name,SKU,Barcode,Price,Fabric,Size,Stock,Cost,Serial numbers\n{line}");
            if (message.Length == 0 && heading == "Name")
            {
                // It means the variant with this SKU, and gives its product another name.
                Assert.Equal([("Name", "Basic", "New"), ("Price", "100000", "5")], preview.Effects.Select(e => (e.What, e.Before, e.After)));
                continue;
            }

            var problem = Assert.Single(preview.Problems);
            Assert.Equal((2, heading), (problem.Line, problem.Heading));
            Assert.Contains(message, problem.Message);
        }

        // The same thing twice in one file, and two names for one SKU.
        Assert.Contains("same options", Assert.Single((await PreviewAsync("Type,Name,SKU,Price,Fabric,Size\nTee,New,N1,5,Cotton,S\nTee,New,N1,5,Cotton,s")).Problems).Message);
        Assert.Contains("another name", Assert.Single((await PreviewAsync("Type,Name,SKU,Price,Fabric,Size\nTee,New,N1,5,Cotton,S\nTee,Newer,N1,5,Cotton,M")).Problems).Message);
        Assert.Contains("several variants", Assert.Single((await PreviewAsync("SKU,Price\nB1,7")).Problems).Message);
        Assert.Equal(2, await _shop.CountAsync("products"));

        // Pieces with serial numbers.
        await ImportOkAsync("Type,Name,SKU,Price,Cost,Serial numbers\nPhone,Pixel 9,P9,9000000,7000000,A1; A2");
        Assert.Equal(2, await _shop.CountAsync("stock_units", "serial IN ('A1', 'A2') AND status = 'InStock'"));
        await _shop.CheckBooksAsync();

        // Stock needs the permission to receive goods, and everything here needs the one for products.
        var clerk = (await _shop.AddStaffAsync([Permission.ManageProducts])).Client;
        const string File = "Type,Name,SKU,Price,Fabric,Stock,Cost\nTee,Clerk,C1,5,Cotton,1,1";
        var look = await PreviewAsync(File);
        Assert.Equal(HttpStatusCode.Forbidden, (await clerk.SendAsync(HttpMethod.Post, "/api/products/import", Body(Encoding.UTF8.GetBytes(File), look.Fingerprint, Guid.NewGuid(), null, null, _shop.LocationId))).Status);
    }

    [Fact]
    public async Task Categories_have_two_levels_and_products_survive_them()
    {
        var (drinks, tea) = (Guid.NewGuid(), Guid.NewGuid());
        Task<Reply> SaveAsync(Guid id, string name, Guid? parentId = null, int position = 0) => _shop.Owner.SendAsync(HttpMethod.Put, $"/api/categories/{id}", new { name, parentId, position });
        Assert.Equal(HttpStatusCode.NoContent, (await SaveAsync(drinks, "Drinks")).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await SaveAsync(tea, "Tea", drinks)).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await SaveAsync(tea, "Tea", drinks)).Status);
        foreach (var wrong in new[] { SaveAsync(Guid.NewGuid(), "Green", tea), SaveAsync(drinks, "Drinks", drinks), SaveAsync(drinks, "Drinks", tea), SaveAsync(Guid.NewGuid(), "drinks"), SaveAsync(Guid.NewGuid(), "A > B"), SaveAsync(Guid.NewGuid(), " ") })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await wrong).Status);
        }

        Assert.Equal(["Drinks", "Drinks > Tea"], (await _shop.GetAsync<List<CategoryResponse>>("/api/categories")).Select(c => c.Path));
        await ImportOkAsync("Type,Name,SKU,Price,Fabric,Category\nTee,Cup,CUP,5,Cotton,drinks > TEA");
        var cup = Assert.Single(await ProductsAsync());
        Assert.Equal(tea, cup.CategoryId);
        Assert.Equal("category_in_use", (await _shop.PostAsync($"/api/categories/{drinks}/remove", new { })).ErrorCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync($"/api/categories/{tea}/remove", new { })).Status);
        Assert.Null(Assert.Single(await ProductsAsync()).CategoryId);
        var changed = await _shop.Owner.SendAsync(HttpMethod.Put, $"/api/products/{cup.Id}", new { name = "Cup", isOnline = true, categoryId = drinks });
        Assert.Equal(drinks, changed.Read<ProductResponse>().CategoryId);
        Assert.Equal(HttpStatusCode.BadRequest, (await _shop.Owner.SendAsync(HttpMethod.Put, $"/api/products/{cup.Id}", new { name = "Cup", isOnline = true, categoryId = tea })).Status);
    }

    private async Task<List<ProductResponse>> ProductsAsync() => (await _shop.GetAsync<List<ProductResponse>>("/api/products")).Where(p => p.Name != "Pixel").ToList();

    private Task<ImportPreview> PreviewAsync(string text, Dictionary<int, string>? columns = null, Guid? type = null) => PreviewAsync(Encoding.UTF8.GetBytes(text), columns, type);

    private async Task<ImportPreview> PreviewAsync(byte[] file, Dictionary<int, string>? columns = null, Guid? type = null)
    {
        var reply = await _shop.PostAsync("/api/products/import/preview", new { file, columns, productTypeId = type, locationId = _shop.LocationId });
        Assert.True(reply.Status == HttpStatusCode.OK, reply.Body);
        return reply.Read<ImportPreview>();
    }

    private Task<Reply> ImportAsync(string text, string expected, Guid? id = null) => _shop.PostAsync("/api/products/import", Body(Encoding.UTF8.GetBytes(text), expected, id ?? Guid.NewGuid(), null, null, _shop.LocationId));

    private async Task ImportOkAsync(string text, Dictionary<int, string>? columns = null, Guid? type = null)
    {
        var preview = await PreviewAsync(text, columns, type);
        Assert.True(preview.ProblemCount == 0, string.Join(", ", preview.Problems));
        var reply = await _shop.PostAsync("/api/products/import", Body(Encoding.UTF8.GetBytes(text), preview.Fingerprint, Guid.NewGuid(), columns, type, _shop.LocationId));
        Assert.True(reply.Status == HttpStatusCode.OK, reply.Body);
    }

    private static object Body(byte[] file, string expected, Guid id, Dictionary<int, string>? columns, Guid? type, Guid? locationId) =>
        new { id, file, fileName = "products.csv", columns, productTypeId = type, locationId, expected };

    /// <summary>Unpacks into far more than it is.</summary>
    private static byte[] Bomb() => Workbook($"<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><sheetData><row>{new string(' ', 70_000_000)}</row></sheetData></worksheet>");

    private static byte[] Workbook(string sheet)
    {
        using var file = new MemoryStream();
        using (var zip = new ZipArchive(file, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, text) in new[]
            {
                ("xl/workbook.xml", "<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets><sheet name=\"a\" r:id=\"r1\"/></sheets></workbook>"),
                ("xl/_rels/workbook.xml.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"r1\" Target=\"a.xml\"/></Relationships>"), ("xl/a.xml", sheet),
            })
            {
                using var part = new StreamWriter(zip.CreateEntry(name).Open());
                part.Write(text);
            }
        }

        return file.ToArray();
    }
}
