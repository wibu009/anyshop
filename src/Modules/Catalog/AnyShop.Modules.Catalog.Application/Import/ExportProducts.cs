using System.Globalization;
using AnyShop.Common.Application;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Application.Spreadsheets;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Domain.Categories;
using AnyShop.Modules.Catalog.Domain.Products;
using AnyShop.Modules.Catalog.Domain.ProductTypes;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Catalog.Application.Import;

/// <summary>All products as a spreadsheet. The same file can come back through the import after somebody changed it.</summary>
/// <param name="IsTemplate">Only the headings, with the ones for the opening stock.</param>
[Requires(Permission.ManageProducts)]
public sealed record ExportProductsQuery(bool IsTemplate) : IQuery<byte[]>;

internal sealed class ExportProductsQueryHandler(IReadDb db) : IQueryHandler<ExportProductsQuery, byte[]>
{
    private static readonly string[] Always = [ImportFields.Type, ImportFields.Name, ImportFields.Sku, ImportFields.Barcode, ImportFields.Price, ImportFields.Weight, ImportFields.Category, ImportFields.Description, ImportFields.Online];
    private static readonly string[] Opening = [ImportFields.Stock, ImportFields.Cost, ImportFields.Serials];

    private static readonly string[] Help =
    [
        "One line is one thing that can be sold. A shirt in three sizes has three lines with the same SKU, and the size in its own column.",
        "Variant SKU: which size or color of the product is meant, however its options change later. For a new line, it can be empty.",
        "Lines with a SKU that the shop has change that product. All other lines add a new one. Nothing is ever deleted.",
        "An empty cell changes nothing.",
        "Category: a new name makes a new category. Write \"Drinks > Tea\" for one inside of another one.",
        "Weight (g): one piece with its box. Carriers charge by weight.",
        "In the web shop: yes or no.",
        "Stock and Cost: only for new products, as the first goods of the shop. Later, use the pages \"Receive goods\" and \"Count stock\".",
        "Every option and attribute of a product type has a column with its name.",
        "You see everything before it is saved.",
    ];

    public async Task<Result<byte[]>> HandleAsync(ExportProductsQuery query, CancellationToken ct)
    {
        var types = await db.Query<ProductType>().OrderBy(t => t.Name).ToListAsync(ct);
        var categories = await db.Query<Category>().ToListAsync(ct);
        var products = query.IsTemplate ? [] : await db.Query<Product>().Include(p => p.Type).Include(p => p.Variants).OrderBy(p => p.Name).ThenBy(p => p.Id).ToListAsync(ct);
        // Two product types can both have a size. That is one column.
        var own = types.Where(t => !t.IsArchived || products.Exists(p => p.ProductTypeId == t.Id))
            .SelectMany(t => t.Options.Where(o => !o.IsArchived).Select(o => o.Name).Concat(t.Attributes.Where(a => !a.IsArchived).Select(a => a.Name))).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        string[] fields = query.IsTemplate ? [.. Always, .. Opening] : [.. Always, ImportFields.Variant];
        var rows = new List<Workbook.Row> { new([.. fields.Select(f => Text(ImportFields.All.First(a => a.Field == f).Heading)), .. own.Select(Text)], 1) };
        foreach (var product in products)
        {
            foreach (var variant in product.Variants.Where(v => !v.IsArchived).OrderBy(v => v.Position))
            {
                rows.Add(new Workbook.Row([.. fields.Select(f => Show(f, product, variant, categories)), .. own.Select(name => ShowOwn(name, product, variant))]));
            }
        }

        return Workbook.Write([new Workbook.Sheet("Products", rows), new Workbook.Sheet("How it works", [.. Help.Select(h => new Workbook.Row([Text(h)]))])]);
    }

    private static Cell Text(string? text) => string.IsNullOrEmpty(text) ? Cell.Empty : new Cell(text, null);

    private static Cell Show(string field, Product product, Variant variant, List<Category> categories) => field switch
    {
        ImportFields.Type => Text(product.Type.Name),
        ImportFields.Name => Text(product.Name),
        ImportFields.Sku => Text(product.Sku),
        ImportFields.Variant => Text(variant.Sku),
        // As a text, because a spreadsheet would cut the zeros at its beginning.
        ImportFields.Barcode => Text(variant.Barcode),
        ImportFields.Price => new Cell(null, variant.Price),
        ImportFields.Weight => variant.Weight is { } grams ? new Cell(null, grams) : Cell.Empty,
        ImportFields.Category => Text(categories.Find(c => c.Id == product.CategoryId)?.PathIn(categories)),
        ImportFields.Description => Text(product.Description),
        _ => Text(product.IsOnline ? "yes" : "no"),
    };

    private static Cell ShowOwn(string name, Product product, Variant variant)
    {
        if (product.Type.Options.FirstOrDefault(o => !o.IsArchived && string.Equals(o.Name, name, StringComparison.OrdinalIgnoreCase)) is { } option)
        {
            return Text(variant.OptionValues.GetValueOrDefault(option.Key));
        }

        var value = product.Type.Attributes.FirstOrDefault(a => !a.IsArchived && string.Equals(a.Name, name, StringComparison.OrdinalIgnoreCase)) is { } attribute ? product.Attributes[attribute.Key]?.ToString() : null;
        return Text(value switch { "true" => "yes", "false" => "no", _ => value });
    }
}
