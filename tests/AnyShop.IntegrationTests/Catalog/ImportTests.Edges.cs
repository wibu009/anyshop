using System.Net;
using System.Text;
using AnyShop.Common.Application.Spreadsheets;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Catalog.Application.Import;
using AnyShop.Modules.Catalog.Application.ProductTypes;

namespace AnyShop.IntegrationTests.Catalog;

/// <summary>Files and moments that are not ordinary.</summary>
public sealed partial class ImportTests
{
    private const string Basic = "Type,Name,SKU,Price,Fabric,Size,Color\nTee,Basic,B1,100,Cotton,S,Red\nTee,Basic,B1,120,Cotton,S,Blue";

    [Fact]
    public async Task An_export_still_means_the_same_after_an_option_was_archived()
    {
        await ImportOkAsync(Basic);
        await _shop.AddTypeAsync("tee", Tee(options: ["Size"]));
        var export = await PreviewAsync(await _shop.Owner.GetByteArrayAsync("/api/products/export"));
        Assert.Equal((0, 0, 1), (export.ProblemCount, export.EffectCount, export.Unchanged));

        // Without the SKU of the variant, nobody knows which of the two is meant.
        Assert.Contains("Variant SKU", Assert.Single((await PreviewAsync("SKU,Size,Price\nB1,S,7")).Problems).Message);
        var one = Assert.Single((await PreviewAsync("SKU,Variant SKU,Size,Price\nB1,b1-s-blue,S,7")).Effects);
        Assert.Equal(("B1-S-BLUE", "Price", "120", "7"), (one.Sku, one.What, one.Before, one.After));
    }

    /// <summary>Rule 2.13. Other systems write a 0 for everything that they do not count.</summary>
    [Fact]
    public async Task A_menu_can_come_with_zeros_but_not_with_stock()
    {
        await _shop.AddTypeAsync("drink", new { name = "Drink", trackingMode = "None", attributes = Array.Empty<object>() });
        const string Head = "Type,Name,SKU,Price,Stock,Cost,Serial numbers\nDrink,Coffee,K1,30000,";
        Assert.Empty((await PreviewAsync(Head + "0,0,")).Problems);
        Assert.Empty((await PreviewAsync(Head + ",,")).Problems);
        Assert.Contains("has no stock", Assert.Single((await PreviewAsync(Head + "5,1,")).Problems).Message);
        Assert.Contains("has no stock", Assert.Single((await PreviewAsync(Head + ",,X1")).Problems).Message);
    }

    [Fact]
    public async Task Lines_that_contradict_each_other_are_mistakes()
    {
        await ImportOkAsync(Basic);
        foreach (var (file, line, message) in new[]
        {
            ("SKU,Size,Color,Price\nB1,S,Red,7\nB1,s,red,8", 3, "same options"), ("SKU,Size,Color,Price\nB1,S,Red,7\nB1-S-RED,,,8", 3, "same options"), ("SKU,Size,Color,Price\nB1-S-RED,M,,7", 2, "another variant"),
            ("SKU,Variant SKU,Size,Color,Price\nB1,B1-S-RED,S,Blue,7", 2, "another variant"), ("SKU,Variant SKU,Size,Color,Price\nB1,NEW-SKU,S,Blue,7", 2, "another variant"),
            ("Type,Name,SKU,Price,Fabric,Size\nTee,New,N1,5,Cotton,S\nTee,New,N1,5,Linen,M", 3, "something else"), ("SKU,Size,Color,Fabric\nB1,S,Red,Linen\nB1,S,Blue,Cotton", 3, "something else"),
            ("SKU,Size,Color,Category\nB1,S,Red,Shirts\nB1,S,Blue,Tops", 3, "something else"), ("Type,Name,SKU,Variant SKU,Price,Fabric\nTee,New,N1,B1-S-RED,5,Cotton", 2, "this SKU already"),
        })
        {
            var problem = Assert.Single((await PreviewAsync(file)).Problems);
            Assert.True(problem.Line == line && problem.Message.Contains(message, StringComparison.Ordinal), $"{file}: {problem}");
        }

        // Some systems add lines for more pictures.
        Assert.Equal((0, 1), (await PreviewAsync("SKU,Variant SKU,Price,Picture\nB1,B1-S-RED,7,a.jpg\nB1,,,b.jpg")) is var more ? (more.ProblemCount, more.EffectCount) : default);
    }

    [Fact]
    public async Task A_shop_keeps_its_own_skus_and_products_that_share_one()
    {
        await ImportOkAsync("Type,Name,SKU,Variant SKU,Price,Fabric,Size\nTee,Red shirt,SH,OWN-1,5,Cotton,S\nTee,Red shirt,SH,OWN-2,5,Cotton,M");
        Assert.Equal(["OWN-1", "OWN-2"], (await ProductsAsync()).Single().Variants.Select(v => v.Sku));
        var type = (await _shop.GetAsync<List<ProductTypeResponse>>("/api/product-types")).Single(t => t.Key == "tee").Id;
        Assert.Equal(HttpStatusCode.Created, (await _shop.PostAsync("/api/products", new { productTypeId = type, name = "Blue shirt", sku = "SH", price = 5, attributes = new { fabric = "Linen" }, options = new { size = new[] { "S" } } })).Status);
        var export = await PreviewAsync(await _shop.Owner.GetByteArrayAsync("/api/products/export"));
        Assert.Equal((0, 0, 2), (export.ProblemCount, export.EffectCount, export.Unchanged));

        // No SKUs at all, and names in other letters.
        var names = $"Type,Name,Price,Fabric\nTee,绿茶,5,Cotton\nTee,红茶,5,Cotton\nTee,绿茶 1,5,Cotton\nTee,红茶 1,5,Cotton\nTee,{new string('a', 70)},5,Cotton";
        await ImportOkAsync(names);
        Assert.Equal((7, 5), (await _shop.CountAsync("products"), (await PreviewAsync(names)).Unchanged));
    }

    [Fact]
    public async Task Barcodes_can_be_swapped_and_moved()
    {
        await ImportOkAsync("Type,Name,SKU,Barcode,Price,Fabric\nTee,X,X1,111,5,Cotton\nTee,Y,Y1,222,5,Cotton");
        await ImportOkAsync("SKU,Barcode\nX1,222\nY1,111");
        await ImportOkAsync("SKU,Barcode\nX1,111\nY1,333");
        await ImportOkAsync("Type,Name,SKU,Barcode,Price,Fabric\n,,X1,444,,\nTee,Z,Z1,111,5,Cotton");
        Assert.Equal([("X1", "444"), ("Y1", "333"), ("Z1", "111")], (await ProductsAsync()).OrderBy(p => p.Name).Select(p => (p.Variants[0].Sku, p.Variants[0].Barcode!)));
        Assert.Equal("Barcode", Assert.Single((await PreviewAsync("SKU,Barcode\nX1,333")).Problems).Heading);
        Assert.Equal(3, Assert.Single((await PreviewAsync("SKU,Barcode\nX1,9\nY1,9")).Problems).Line);
    }

    [Fact]
    public async Task Attributes_that_a_type_asks_for_later_can_come_from_a_file()
    {
        await ImportOkAsync("Type,Name,SKU,Price,Fabric\nTee,Basic,B1,100,Cotton");
        await _shop.AddTypeAsync("tee", Tee(more: ["Origin", "Care", "Title", "Group"]));
        // Only a price: that somebody has to fill in the rest is no reason to refuse it.
        await ImportOkAsync("SKU,Price,Fabric\nB1,110,Cotton");
        await ImportOkAsync("Name,SKU,Category,Origin,Care,Title,Group\nBasic,B1,Shirts,Hue,Cold,Dr.,Two");
        var basic = Assert.Single(await ProductsAsync());
        Assert.Equal(("Basic", "Hue", "Cold", "Dr.", "Two"), (basic.Name, basic.Attributes["origin"]!.ToString(), basic.Attributes["care"]!.ToString(), basic.Attributes["title"]!.ToString(), basic.Attributes["group"]!.ToString()));
        var columns = (await PreviewAsync(await _shop.Owner.GetByteArrayAsync("/api/products/export"))).Columns;
        Assert.All(columns.Where(c => c.Heading is "Title" or "Group"), c => Assert.Equal(ImportFields.Own, c.Field));
    }

    [Fact]
    public async Task Many_serial_numbers_arrive_and_wrong_ones_are_found_first()
    {
        await _shop.AddPhoneAsync();
        string Serials(int phone, int count) => string.Join(";", Enumerable.Range(0, count).Select(i => $"{phone}-{i}"));
        var file = new StringBuilder("Type,Name,SKU,Price,Cost,Serial numbers\n");
        foreach (var phone in Enumerable.Range(1, 30))
        {
            file.AppendLine($"Phone,Phone {phone},P{phone},9,7,{Serials(phone, phone == 1 ? 1200 : 20)}");
        }

        await ImportOkAsync(file.ToString());
        Assert.Equal(1200 + (29 * 20), await _shop.CountAsync("stock_units", "status = 'InStock'"));
        await _shop.CheckBooksAsync();
        foreach (var (serials, message) in new[] { ("A1; a1", "A1 is there twice"), (new string('x', 65), "at most 64"), (new string('x', 40_000), "32767") })
        {
            var problem = Assert.Single((await PreviewAsync($"Type,Name,SKU,Price,Cost,Serial numbers\nPhone,New,N1,9,7,{serials}")).Problems);
            Assert.Equal((2, "Serial numbers"), (problem.Line, problem.Heading));
            Assert.Contains(message, problem.Message, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task The_same_id_never_stands_for_another_file()
    {
        const string File = "Type,Name,SKU,Price,Fabric\nTee,Basic,B1,100,Cotton";
        var (id, look) = (Guid.NewGuid(), await PreviewAsync(File));
        Assert.Equal(HttpStatusCode.OK, (await ImportAsync(File, look.Fingerprint, id)).Status);
        Assert.Equal(HttpStatusCode.OK, (await ImportAsync(File, look.Fingerprint, id)).Status);
        Assert.Equal("request_id_reused", (await ImportAsync(File.Replace("100", "200", StringComparison.Ordinal), look.Fingerprint, id)).ErrorCode);
    }

    [Fact]
    public async Task An_import_and_others_at_the_same_moment_take_turns()
    {
        await ImportOkAsync("Type,Name,SKU,Price,Fabric\nTee,Basic,B1,100,Cotton");
        var type = (await _shop.GetAsync<List<ProductTypeResponse>>("/api/product-types")).Single(t => t.Key == "tee").Id;
        const string Change = "Type,Name,SKU,Price,Fabric\nTee,Basic,B1,110,Cotton\nTee,Other,O1,110,Cotton";
        var look = await PreviewAsync(Change);
        var replies = await _shop.Database.OverlapInOrderAsync($"SELECT 1 FROM product_types WHERE id = '{type}' FOR UPDATE",
            () => _shop.PostAsync("/api/products", new { productTypeId = type, name = "New", sku = "N1", price = 5, attributes = new { fabric = "Linen" } }), () => ImportAsync(Change, look.Fingerprint));
        Assert.All(replies, r => Assert.True((int)r.Status < 300, r.Body));

        // Whoever is first, no product has a value that its type does not know.
        var draft = await _shop.Owner.CreateDraftAsync(new Change("productTypes", "tee", Tee(fabric: "Number")));
        const string Late = "Type,Name,SKU,Price,Fabric\nTee,Late,L1,5,Cotton";
        Assert.NotEmpty(draft.Problems);
        await _shop.Database.ExecuteAsync("UPDATE products SET attributes = '{}'");
        draft = await _shop.Owner.CreateDraftAsync(new Change("productTypes", "tee", Tee(fabric: "Number")));
        await _shop.Owner.DraftActionAsync(draft, "approve");
        look = await PreviewAsync(Late);
        replies = await _shop.Database.OverlapAsync($"SELECT 1 FROM product_types WHERE id = '{type}' FOR UPDATE", () => _shop.Owner.DraftActionAsync(draft, "publish"), () => ImportAsync(Late, look.Fingerprint));
        Assert.Single(replies, r => (int)r.Status < 300);
        Assert.All(replies, r => Assert.True((int)r.Status < 500, r.Body));
    }

    [Fact]
    public async Task A_category_that_is_removed_right_now_is_a_clear_answer()
    {
        var (shirts, look) = (Guid.NewGuid(), "Type,Name,SKU,Price,Fabric\nTee,Basic,B1,100,Cotton");
        await _shop.Owner.SendAsync(HttpMethod.Put, $"/api/categories/{shirts}", new { name = "Shirts", position = 0 });
        await ImportOkAsync(look);
        var product = Assert.Single(await ProductsAsync()).Id;
        // The removal waits for the row of the category, and the change of the product for the removal.
        var replies = await _shop.Database.OverlapInOrderAsync($"SELECT 1 FROM categories WHERE id = '{shirts}' FOR UPDATE",
            () => _shop.PostAsync($"/api/categories/{shirts}/remove", new { }), () => _shop.Owner.SendAsync(HttpMethod.Put, $"/api/products/{product}", new { name = "Basic", isOnline = true, categoryId = shirts }));
        Assert.Equal([HttpStatusCode.NoContent, HttpStatusCode.BadRequest], replies.Select(r => r.Status));
    }

    [Fact]
    public void Files_are_read_as_their_authors_meant_them()
    {
        Assert.Equal(["T", "B1", "1,250,000", "1,000,000"], Rows("Type;SKU;Price;Cost\nT;B1;1,250,000;1,000,000")[1]);
        Assert.Equal(["Phone", "P1", "a;b;c;d;e;f"], Rows("Type,SKU,Serial numbers\nPhone,P1,a;b;c;d;e;f\nPhone,P2,g;h;i;j")[1]);
        Assert.Equal(["a", "b\nc", "d;e"], Rows("x,y,z\na,\"b\nc\",\"d;e\"")[1]);

        static string Sheet(string cells) => $"<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><sheetData><row>{cells}</row></sheetData></worksheet>";
        var row = SheetReader.Read(Workbook(Sheet("<c><v>12.345</v></c><c t=\"inlineStr\"><is><t>12.345</t></is></c><c t=\"inlineStr\"><is><t>a_xD800_b</t></is></c>")), 5)![0];
        Assert.Equal((true, false, "12.345"), (row.IsNumber(0), row.IsNumber(1), row[0]));
        Assert.Equal("a\uFFFDb", row[2]);
        // One long text, or many of them, cannot fill the memory.
        Assert.Equal(SheetReader.MostCharacters + 1, SheetReader.Read(Workbook(Sheet($"<c t=\"inlineStr\"><is><t>{new string('x', 5_000_000)}</t></is></c>")), 5)![0][0].Length);

        static IReadOnlyList<SheetRow> Rows(string text) => SheetReader.Read(Encoding.UTF8.GetBytes(text), 100)!;
    }

    private static object Tee(string[]? options = null, string[]? more = null, string fabric = "Choice") => new
    {
        name = "Tee", options = (options ?? ["Size", "Color"]).Select(o => new { key = o.ToLowerInvariant(), name = o, values = Array.Empty<string>() }),
        attributes = new[] { new { key = "fabric", name = "Fabric", kind = fabric, required = true, choices = fabric == "Choice" ? new[] { "Cotton", "Linen" } : null } }
            .Concat((more ?? []).Select(m => new { key = m.ToLowerInvariant(), name = m, kind = "Text", required = true, choices = (string[]?)null })),
    };
}
