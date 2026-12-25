using System.Globalization;
using AnyShop.Common.Domain;

namespace AnyShop.Modules.Catalog.Application.Import;

/// <summary>What a column of the file can mean.</summary>
public static class ImportFields
{
    public const string Type = "type";
    public const string Name = "name";
    public const string Sku = "sku";

    /// <summary>One size or color of a product. Without it, the options say which one is meant.</summary>
    public const string Variant = "variant";
    public const string Barcode = "barcode";
    public const string Price = "price";

    /// <summary>Grams of one piece with its box.</summary>
    public const string Weight = "weight";
    public const string Category = "category";
    public const string Description = "description";
    public const string Online = "online";
    public const string Stock = "stock";
    public const string Cost = "cost";
    public const string Serials = "serials";

    /// <summary>An option or attribute of the product type with the name of the column, such as Size or Author.</summary>
    public const string Own = "own";
    public const string Nothing = "";

    /// <summary>The headings that an export writes. Somebody else's file can say it in another way.</summary>
    internal static readonly IReadOnlyList<(string Field, string Heading, string[] Others)> All =
    [
        (Type, "Type", ["PRODUCTTYPE", "KIND"]), (Name, "Name", ["PRODUCT", "PRODUCTNAME", "TITLE"]), (Sku, "SKU", ["CODE", "PRODUCTCODE", "HANDLE"]), (Variant, "Variant SKU", []),
        (Barcode, "Barcode", ["EAN", "GTIN", "UPC", "VARIANTBARCODE"]), (Price, "Price", ["SELLINGPRICE", "VARIANTPRICE", "RETAILPRICE"]), (Weight, "Weight (g)", ["WEIGHT", "GRAMS", "VARIANTGRAMS"]), (Category, "Category", ["PRODUCTCATEGORY", "GROUP"]),
        (Description, "Description", ["BODY", "DETAILS"]), (Online, "In the web shop", ["ONLINE", "PUBLISHED"]), (Stock, "Stock", ["QUANTITY", "QTY", "ONHAND", "VARIANTINVENTORYQTY"]),
        (Cost, "Cost", ["UNITCOST", "COSTPERITEM", "PURCHASEPRICE"]), (Serials, "Serial numbers", ["SERIALS", "SERIAL", "IMEI"]),
    ];

    /// <summary>The headings of an export mean what they say. Other files are guessed, and a person corrects the guess.</summary>
    /// <param name="own">The names and keys of all options and attributes, as <see cref="PlainLetters.ToCode"/>.</param>
    internal static List<string> Guess(IReadOnlyList<string> headings, IReadOnlySet<string> own)
    {
        var codes = headings.Select(PlainLetters.ToCode).ToList();
        // "Title" is the name of the product, unless there is a column "Name" already. Then it is something of the shop itself.
        var exact = All.Where(f => codes.Contains(PlainLetters.ToCode(f.Heading))).Select(f => f.Field).ToHashSet();
        // "Weight" can also be an attribute that the shop made itself, for example of coffee. Then it stays that.
        var used = new HashSet<string>();
        return codes.Select(code =>
        {
            var field = All.FirstOrDefault(f => PlainLetters.ToCode(f.Heading) == code || (f.Others.Contains(code) && !exact.Contains(f.Field) && !(f.Field == Weight && own.Contains(code)))).Field;
            return field is not null && used.Add(field) ? field : code.Length > 0 && own.Contains(code) ? Own : Nothing;
        }).ToList();
    }

    /// <summary>People and programs write 1,234,000 or 1.234.000 or 1 234 000.</summary>
    /// <returns>Null if it is no number, or if nobody can tell what it means.</returns>
    internal static decimal? ReadNumber(string text, Currency currency)
    {
        var plain = text.Replace(" ", "", StringComparison.Ordinal);
        foreach (var (thousands, point) in new[] { (',', '.'), ('.', ',') })
        {
            var parts = plain.Split(thousands);
            var last = parts[^1].Split(point);
            // One group is only clear if the currency has no decimals: 1.234 could be a price with three of them.
            if (parts.Length > 1 && parts[0].Length is >= 1 and <= 3 && parts[0][0] != '0' && parts[1..^1].All(p => p.Length == 3) && last[0].Length == 3 && last.Length <= 2 && (parts.Length > 2 || last.Length == 2 || currency.Decimals == 0))
            {
                plain = $"{string.Concat(parts[..^1])}{last[0]}{(last.Length == 2 ? $".{last[1]}" : "")}";
                break;
            }
        }

        return decimal.TryParse(plain, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number) ? number : null;
    }

    /// <summary>A weight, a length or a volume. The currency says nothing about them, and 1.500 can be both.</summary>
    /// <returns>Null if nobody can tell what it means.</returns>
    internal static decimal? ReadDivided(string text, Currency currency)
    {
        var parts = text.Replace(" ", "", StringComparison.Ordinal).Split('.', ',');
        return parts.Length != 2 ? ReadNumber(text, currency)
            : parts[1].Length == 3 && !parts[0].StartsWith('0') ? null
            : decimal.TryParse(string.Join('.', parts), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number) ? number : null;
    }

    internal static bool? ReadYesNo(string text) => text.ToUpperInvariant() switch
    {
        "YES" or "Y" or "TRUE" or "1" or "X" => true,
        "NO" or "N" or "FALSE" or "0" => false,
        _ => null,
    };
}
