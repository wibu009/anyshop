using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Spreadsheets;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Application.Categories;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Catalog.Domain.Categories;
using AnyShop.Modules.Catalog.Domain.Products;
using AnyShop.Modules.Catalog.Domain.ProductTypes;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Catalog.Application.Import;

/// <summary>What a file does, with every mistake that is in it.</summary>
internal sealed class ImportPlan(IReadOnlyList<ImportColumn> columns)
{
    private const int MostShown = 300;

    public int Lines { get; set; }
    public int Unchanged { get; set; }
    public int SkippedStock { get; set; }
    public int NewVariants { get; set; }
    public HashSet<Guid> Changed { get; } = [];
    public List<Product> NewProducts { get; } = [];
    public List<string> NewCategories { get; } = [];
    public List<ImportProblem> Problems { get; } = [];
    public List<ImportEffect> Effects { get; } = [];
    public List<OpeningStockLine> Stock { get; } = [];
    public List<(string Sku, Guid Id, decimal Before, decimal After)> Prices { get; } = [];

    /// <summary>Barcodes that another variant has until this import is saved. No two can have the same one, not even for a moment.</summary>
    public List<(Variant Variant, string Barcode)> MovedBarcodes { get; } = [];

    public ImportPreview ToPreview() => new(
        columns, Lines, NewProducts.Count, NewVariants, Changed.Count, Unchanged, Stock.Count, SkippedStock, NewCategories, Problems.Count, [.. Problems.OrderBy(p => p.Line).Take(MostShown)],
        Effects.Count, [.. Effects.Take(MostShown)], RequestFingerprint.Of(new { Effects, NewCategories, Problems = Problems.Count }));
}

/// <summary>
/// Reads the lines of a file, compares them with the shop, and changes the products in memory. The preview throws the result
/// away and the import saves it, so both always say the same.
/// </summary>
internal sealed class ProductImporter(IProductRepository products, IProductTypeRepository types, ICategoryRepository categories, IUnitOfWork unitOfWork, IReadDb db, Currency currency)
{
    private const int MostLines = 5_000;
    private const int MostOfSerial = 64;

    private static readonly Error NoFile = Error.InvalidField("file", "Choose a file.");
    private static readonly Error Unreadable = Error.InvalidField("file", "This is not an xlsx file, and not a text with commas either. If the letters are wrong, save it as \"CSV UTF-8\" or as xlsx.");
    private static readonly Error TooLong = Error.InvalidField("file", "The file has more than 5000 lines. Split it into several files.");
    private static readonly Error CellTooLong = Error.InvalidField("file", "This cell has more than 32767 characters.");
    private static readonly Error Disagrees = Error.InvalidField("sku", "This SKU belongs to another variant than the options in this line.");
    private static readonly Error SameAgain = Error.InvalidField("sku", "Another line has the same product with the same options.");
    private static readonly Error Contradicts = Error.InvalidField("own", "Another line of the same product says something else.");
    private static readonly Error Empty = Error.InvalidField("file", "The file needs one line with headings and at least one product below it.");

    /// <param name="takesStock">The file also says what the shop has of new products.</param>
    /// <param name="isLocked">Nobody can change these products until the transaction ends.</param>
    public async Task<Result<ImportPlan>> PlanAsync(byte[]? file, IReadOnlyDictionary<int, string>? chosen, Guid? typeId, bool takesStock, bool isLocked, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
        {
            return NoFile;
        }

        if (SheetReader.Read(file, MostLines) is not { } rows)
        {
            return Unreadable;
        }

        if (rows.Count > MostLines)
        {
            return TooLong;
        }

        // Some systems write a title above the headings.
        var top = rows.Take(10).Index().FirstOrDefault(r => r.Item.Count(c => c.Length > 0) >= 2, (-1, []));
        if (top.Index < 0)
        {
            return Empty;
        }

        if (isLocked)
        {
            // In the same order as everywhere else: the categories, the types, the addresses, and then the products.
            await unitOfWork.LockAsync(CategoryLock.Key, ct);
            await types.LockAllAsync(ct);
            await unitOfWork.LockAsync("product-slug", ct);
        }

        var allTypes = await types.GetAllAsync(ct);
        var own = allTypes.SelectMany(t => t.Options.Select(o => o.Name).Concat(t.Options.Select(o => o.Key)).Concat(t.Attributes.Select(a => a.Name)).Concat(t.Attributes.Select(a => a.Key))).Select(PlainLetters.ToCode).ToHashSet();
        var headings = top.Item.Select(Short).ToList();
        var guess = ImportFields.Guess(headings, own);
        var fields = headings.Select((_, i) => chosen is null ? guess[i] : chosen.GetValueOrDefault(i, ImportFields.Nothing)).ToList();
        var lines = rows.Skip(top.Index + 1).Select((cells, i) => new Line(top.Index + i + 2, cells, fields, headings)).Where(l => !l.IsEmpty).ToList();
        var plan = new ImportPlan([.. headings.Select((heading, i) => new ImportColumn(i, heading, fields[i], lines.Select(l => l.At(i)).FirstOrDefault(v => v.Length > 0) is { } example ? Short(example) : null))]) { Lines = lines.Count };
        if (lines.Count == 0)
        {
            return Empty;
        }

        var known = await db.Query<Product>().Select(p => new KnownProduct(p.Id, p.Sku, p.Name)).ToListAsync(ct);
        var variants = await db.Query<Variant>().Select(v => new KnownVariant(v.Id, v.ProductId, v.Sku, v.Barcode, v.IsArchived)).ToListAsync(ct);
        var work = new Work(plan, allTypes, allTypes.FirstOrDefault(t => t.Id == typeId), [.. await categories.GetAllAsync(ct)], variants, [.. await products.GetSlugsAsync(ct)], takesStock);
        var found = new List<(Line Line, string Sku, Guid? ProductId)>();
        var (byProductSku, byVariantSku) = (known.ToLookup(p => p.Sku), variants.ToDictionary(v => v.Sku, v => v.ProductId));
        foreach (var line in lines)
        {
            if (line.TooLong() is { } column)
            {
                plan.Problems.Add(new ImportProblem(line.Number, headings[column], CellTooLong.Message));
            }
            else if (SkuOf(line) is not { Length: > 0 } sku)
            {
                work.Fail(line, ImportFields.Name, Error.InvalidField("name", "Every line needs a name or a SKU."));
            }
            else if (Find(line, sku) is { IsSuccess: true } product)
            {
                found.Add((line, sku, product.Value.Id));
            }
            else
            {
                work.Fail(line, ImportFields.Sku, Error.InvalidField("sku", "Several products have this SKU, so nobody knows which one is meant."));
            }
        }

        var loaded = (await products.LoadAsync([.. found.Select(f => f.ProductId).OfType<Guid>().Distinct()], isLocked, ct)).ToDictionary(p => p.Id);
        // A product can have lines with its own SKU and others with those of its variants.
        foreach (var group in found.GroupBy(f => (f.ProductId, Sku: f.ProductId is null ? f.Sku : "")))
        {
            // Some systems add lines for more pictures, which only repeat the SKU.
            var same = group.Select(f => (f.Line, f.Sku)).Where((f, n) => n == 0 || !f.Line.OnlyHasSku).ToList();
            if (group.Key.ProductId is { } id)
            {
                Change(work, loaded[id], same);
            }
            else
            {
                Create(work, group.Key.Sku, [.. same.Select(f => f.Line)]);
            }
        }

        work.SettleBarcodes();
        return plan;

        // The product that a line means, or none if it is new.
        Result<(Guid? Id, bool)> Find(Line line, string sku)
        {
            var same = byProductSku[sku].ToList();
            if (line[ImportFields.Variant].ToUpperInvariant() is { Length: > 0 } wanted && byVariantSku.TryGetValue(wanted, out var owner) && (line[ImportFields.Sku].Length == 0 || same.Exists(p => p.Id == owner)))
            {
                return (owner, true);
            }

            if (same.Count > 1)
            {
                same = [.. same.Where(p => string.Equals(p.Name, line[ImportFields.Name], StringComparison.OrdinalIgnoreCase))];
                if (same.Count != 1)
                {
                    return ProductErrors.ProductNotFound;
                }
            }

            return (same is [var one] ? one.Id : byVariantSku.TryGetValue(sku, out var product) ? product : null, true);
        }
    }

    private static string Short(string text) => text.Length <= 200 ? text : $"{text[..199]}…";

    /// <summary>A shop without SKUs still gets the same product when it imports the file again.</summary>
    private static string SkuOf(Line line)
    {
        foreach (var field in new[] { ImportFields.Sku, ImportFields.Barcode })
        {
            if (line[field].Length > 0)
            {
                return line[field].ToUpperInvariant();
            }
        }

        var name = line[ImportFields.Name];
        if (name.Length == 0)
        {
            return line[ImportFields.Variant].ToUpperInvariant();
        }

        // Names in other letters, and very long ones, would get the same code or none.
        var code = PlainLetters.ToCode(name);
        return code.Length <= 40 && code.Length == name.Count(char.IsLetterOrDigit)
            ? code : $"{code[..Math.Min(code.Length, 30)]}-{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(name.ToUpperInvariant())))[..8]}".TrimStart('-');
    }

    private void Create(Work work, string sku, List<Line> lines)
    {
        var first = lines[0];
        var (before, effects) = (work.Plan.Problems.Count, work.Plan.Effects.Count);
        var type = first[ImportFields.Type] is { Length: > 0 } wanted
            ? work.Types.FirstOrDefault(t => !t.IsArchived && (string.Equals(t.Name, wanted, StringComparison.OrdinalIgnoreCase) || string.Equals(t.Key, wanted, StringComparison.OrdinalIgnoreCase)))
            : work.Usual;
        if (type is null)
        {
            work.Fail(first, ImportFields.Type, Error.InvalidField("type", "There is no such product type. Choose one for the whole file, or write its name into the line."));
            return;
        }

        var attributes = MergeAttributes(work, lines, type).ToDictionary(a => a.Key, a => a.Value.Value);
        var (_, options) = ReadOwn(work, first, type);
        var price = ReadPrice(work, first);
        var created = Product.Create(type, first[ImportFields.Name], attributes, options.ToDictionary(o => o.Key, o => new List<string> { o.Value }), sku, barcode: null, price ?? 0, currency);
        if (price is null && first[ImportFields.Price].Length == 0)
        {
            work.Fail(first, ImportFields.Price, Error.InvalidField("price", "A new product needs a price."));
        }

        if (!created.IsSuccess)
        {
            foreach (var (field, message) in created.Error.Fields.DefaultIfEmpty(new("sku", created.Error.Message)))
            {
                work.Plan.Problems.Add(new ImportProblem(first.Number, HeadingOf(first, type, field), message));
            }

            return;
        }

        var product = created.Value;
        Describe(work, product, lines, isNew: true);
        product.SetSlug(work.FreeSlug(product.Name));
        foreach (var line in lines)
        {
            var values = line == first ? options : ReadOwn(work, line, type).Options;
            if (line != first && !AddVariant(work, product, line, values))
            {
                continue;
            }

            var variant = product.FindVariant(values)!;
            TakeSku(work, line, variant);
            SetBarcode(work, line, variant, isNew: true);
            SetWeight(work, line, variant, isNew: true);
            TakeStock(work, line, type, variant, isNew: true);
        }

        if (work.Plan.Problems.Count > before)
        {
            return;
        }

        work.Plan.NewProducts.Add(product);
        work.Plan.NewVariants += product.Variants.Count;
        // Before what happens to its variants.
        work.Plan.Effects.Insert(effects, new ImportEffect(first.Number, sku, product.Name, "NewProduct", null, DecimalText.Format(product.Variants.First().Price)));
    }

    private void Change(Work work, Product product, List<(Line Line, string Sku)> all)
    {
        var (effects, type, seen) = (work.Plan.Effects.Count, product.Type, new HashSet<Guid>());
        List<Line> lines = [.. all.Select(l => l.Line)];
        Describe(work, product, lines, isNew: false);
        foreach (var (line, sku) in all)
        {
            var (_, options) = ReadOwn(work, line, type);
            var own = line[ImportFields.Variant].ToUpperInvariant();
            var fit = FindVariants(product, sku, own, options);
            if (!fit.IsSuccess)
            {
                work.Fail(line, ImportFields.Sku, fit.Error);
                continue;
            }

            var variant = fit.Value.FirstOrDefault();
            var isNew = variant is null;
            if (variant is not null && !seen.Add(variant.Id))
            {
                work.Fail(line, ImportFields.Sku, SameAgain);
                continue;
            }

            if (variant is null)
            {
                if (!AddVariant(work, product, line, options))
                {
                    continue;
                }

                variant = product.FindVariant(options)!;
                seen.Add(variant.Id);
                TakeSku(work, line, variant);
                work.Plan.NewVariants++;
                work.Plan.Effects.Add(new ImportEffect(line.Number, variant.Sku, Label(product, variant), "NewVariant", null, DecimalText.Format(variant.Price)));
            }
            else if (ReadPrice(work, line) is { } price && price != variant.Price)
            {
                var checks = new InputChecks();
                currency.CheckUnitAmount(checks, price, "price", "Price");
                if (checks.Error is { } error)
                {
                    work.Fail(line, ImportFields.Price, error);
                    continue;
                }

                work.Plan.Prices.Add((variant.Sku, variant.Id, variant.Price, price));
                Note(work, line, product, variant, "Price", DecimalText.Format(variant.Price), DecimalText.Format(price));
                variant.ChangePrice(price);
            }

            SetBarcode(work, line, variant, isNew);
            SetWeight(work, line, variant, isNew);
            TakeStock(work, line, type, variant, isNew);
        }

        if (work.Plan.Effects.Count > effects)
        {
            work.Plan.Changed.Add(product.Id);
        }
        else
        {
            work.Plan.Unchanged++;
        }
    }

    /// <summary>The variant that a line means, or none if it is new. A SKU is certain, and options can fit several variants.</summary>
    private static Result<IReadOnlyList<Variant>> FindVariants(Product product, string sku, string variantSku, Dictionary<string, string> options)
    {
        var named = product.Variants.FirstOrDefault(v => v.Sku == variantSku) ?? (product.Sku == sku ? null : product.Variants.FirstOrDefault(v => v.Sku == sku));
        if (named is not null)
        {
            return options.All(o => string.Equals(named.OptionValues.GetValueOrDefault(o.Key), o.Value, StringComparison.OrdinalIgnoreCase)) ? Result.From<IReadOnlyList<Variant>>([named]) : Disagrees;
        }

        var fit = product.FindVariants(options);
        return fit.Count switch
        {
            > 1 => Error.InvalidField("sku", "Several variants fit. Write into the column \"Variant SKU\" which one is meant, as an export does."),
            // The options are those of a variant with another SKU.
            1 when variantSku.Length > 0 => Disagrees,
            0 when options.Count == 0 => Error.InvalidField("sku", "This product has several variants. Say which one, for example with its size."),
            _ => Result.From(fit),
        };
    }

    /// <summary>What all variants of a product have in common. An empty cell changes nothing.</summary>
    private void Describe(Work work, Product product, List<Line> lines, bool isNew)
    {
        // The first line that says something about it. Most systems repeat it on every line, and some only write it once.
        Line? With(string field, StringComparison comparison = StringComparison.OrdinalIgnoreCase)
        {
            var first = lines.Find(l => l[field].Length > 0);
            if (first is not null && lines.Find(l => l[field].Length > 0 && !string.Equals(l[field], first[field], comparison)) is { } other)
            {
                work.Fail(other, field, field == ImportFields.Name ? Error.InvalidField("name", "Another line has the same SKU and another name.") : Contradicts);
            }

            return first;
        }

        if (isNew)
        {
            With(ImportFields.Type);
        }

        var checks = new InputChecks();
        var name = With(ImportFields.Name, StringComparison.Ordinal) is { } named ? checks.Text(named[ImportFields.Name], "name", "Name", 200) : product.Name;
        var description = With(ImportFields.Description, StringComparison.Ordinal) is { } described ? checks.Text(described[ImportFields.Description], "description", "The description", 5000) : product.Description;
        var isOnline = product.IsOnline;
        if (With(ImportFields.Online) is { } shown)
        {
            if (ImportFields.ReadYesNo(shown[ImportFields.Online]) is { } answer)
            {
                isOnline = answer;
            }
            else
            {
                work.Fail(shown, ImportFields.Online, Error.InvalidField("online", "Write yes or no."));
            }
        }

        if (product.Type.IsIngredient && isOnline)
        {
            work.Fail(lines[0], ImportFields.Online, ProductErrors.IngredientOnline);
        }

        foreach (var (field, message) in checks.Error?.Fields ?? new Dictionary<string, string>())
        {
            work.Plan.Problems.Add(new ImportProblem(lines[0].Number, lines[0].HeadingOf(field), message));
        }

        var category = With(ImportFields.Category) is { } sorted ? work.FindCategory(sorted, categories) : product.CategoryId;
        if (!isNew)
        {
            Compare("Name", product.Name, name);
            Compare("Description", product.Description, description);
            Compare("Online", product.IsOnline ? "yes" : "no", isOnline ? "yes" : "no");
            Compare("Category", work.PathOf(product.CategoryId), work.PathOf(category));
            ChangeAttributes(work, product, lines);
        }

        product.Change(name, description, isOnline, product.ImageIds);
        product.PutInto(category);

        void Compare(string what, string before, string after)
        {
            if (before != after)
            {
                work.Plan.Effects.Add(new ImportEffect(lines[0].Number, product.Sku, product.Name, what, before, after));
            }
        }
    }

    private static void ChangeAttributes(Work work, Product product, List<Line> lines)
    {
        var wanted = MergeAttributes(work, lines, product.Type);
        var before = wanted.Keys.ToDictionary(key => key, key => product.Attributes[key]?.ToString() ?? "");
        var changed = product.ChangeAttributes(wanted.ToDictionary(a => a.Key, a => a.Value.Value));
        foreach (var (field, message) in changed.IsSuccess ? new Dictionary<string, string>() : changed.Error.Fields)
        {
            var key = field["attributes.".Length..];
            work.Plan.Problems.Add(new ImportProblem(wanted[key].Line.Number, NameOf(key), message));
        }

        foreach (var (key, (line, _)) in wanted.Where(a => changed.IsSuccess && product.Attributes[a.Key]?.ToString() is { } after && after != before[a.Key]))
        {
            work.Plan.Effects.Add(new ImportEffect(line.Number, product.Sku, product.Name, NameOf(key), before[key], product.Attributes[key]!.ToString(), IsOwn: true));
        }

        string NameOf(string key) => product.Type.Attributes.First(a => a.Key == key).Name;
    }

    /// <summary>The attributes belong to the whole product, so its lines cannot say different things.</summary>
    private static Dictionary<string, (Line Line, JsonElement Value)> MergeAttributes(Work work, List<Line> lines, ProductType type)
    {
        var all = new Dictionary<string, (Line Line, JsonElement Value)>();
        foreach (var line in lines)
        {
            // Mistakes in options are found where the variant is.
            foreach (var (key, value) in ReadOwn(work, line, type, isSilent: true).Attributes)
            {
                if (!all.TryAdd(key, (line, value)) && all[key].Value.GetRawText() != value.GetRawText())
                {
                    work.Plan.Problems.Add(new ImportProblem(line.Number, type.Attributes.First(a => a.Key == key).Name, Contradicts.Message));
                }
            }
        }

        return all;
    }

    /// <summary>A new variant gets the SKU from the file, or one that is made of its options.</summary>
    private static void TakeSku(Work work, Line line, Variant variant)
    {
        if (line[ImportFields.Variant] is { Length: > 0 } wanted)
        {
            var checks = new InputChecks();
            var sku = checks.Text(wanted, "variant", "SKU", Variant.MaxSkuLength).ToUpperInvariant();
            if (checks.Error is { } error)
            {
                work.Fail(line, ImportFields.Variant, error);
                return;
            }

            variant.ChooseSku(sku);
        }

        if (!work.TakeSku(variant.Sku))
        {
            work.Fail(line, line[ImportFields.Variant].Length > 0 ? ImportFields.Variant : ImportFields.Sku, Error.InvalidField("sku", "Another product has this SKU already."));
        }
    }

    private bool AddVariant(Work work, Product product, Line line, Dictionary<string, string> options)
    {
        if (product.FindVariant(options) is not null)
        {
            work.Fail(line, ImportFields.Sku, SameAgain);
            return false;
        }

        if (ReadPrice(work, line) is not { } price)
        {
            if (line[ImportFields.Price].Length == 0)
            {
                work.Fail(line, ImportFields.Price, Error.InvalidField("price", "A new product needs a price."));
            }

            return false;
        }

        var added = product.AddVariants(options.ToDictionary(o => o.Key, o => new List<string> { o.Value }), price, work.Skus, currency);
        if (!added.IsSuccess)
        {
            work.Fail(line, ImportFields.Sku, added.Error);
        }

        return added.IsSuccess;
    }

    /// <summary>The columns that mean an option or attribute of this product type.</summary>
    /// <param name="isSilent">Somebody else reports the mistakes.</param>
    private static (Dictionary<string, JsonElement> Attributes, Dictionary<string, string> Options) ReadOwn(Work work, Line line, ProductType type, bool isSilent = false)
    {
        var (attributes, options) = (new Dictionary<string, JsonElement>(), new Dictionary<string, string>());
        foreach (var (heading, value) in line.Own())
        {
            var code = PlainLetters.ToCode(heading);
            bool Means(string key, string name) => string.Equals(name, heading, StringComparison.OrdinalIgnoreCase) || PlainLetters.ToCode(name) == code || PlainLetters.ToCode(key) == code;
            if (type.Options.FirstOrDefault(o => !o.IsArchived && Means(o.Key, o.Name)) is { } option)
            {
                options[option.Key] = value;
            }
            else if (type.Attributes.FirstOrDefault(a => !a.IsArchived && Means(a.Key, a.Name)) is { } attribute)
            {
                attributes[attribute.Key] = attribute.Kind switch
                {
                    AttributeKind.YesNo when ImportFields.ReadYesNo(value) is { } answer => JsonSerializer.SerializeToElement(answer),
                    AttributeKind.Choice => JsonSerializer.SerializeToElement(attribute.Choices.FirstOrDefault(c => string.Equals(c, value, StringComparison.OrdinalIgnoreCase)) ?? value),
                    _ => JsonSerializer.SerializeToElement(value),
                };
            }
            else if (!isSilent)
            {
                work.Plan.Problems.Add(new ImportProblem(line.Number, heading, Error.InvalidField("own", $"The product type \"{type.Name}\" has nothing with this name.").Message));
            }
        }

        return (attributes, options);
    }

    private decimal? ReadPrice(Work work, Line line)
    {
        if (line[ImportFields.Price] is not { Length: > 0 } text)
        {
            return null;
        }

        if (line.NumberOf(ImportFields.Price, currency) is { } price)
        {
            return price;
        }

        work.Fail(line, ImportFields.Price, Error.InvalidField("price", "This is not a price."));
        return null;
    }

    private static void SetBarcode(Work work, Line line, Variant variant, bool isNew)
    {
        if (line[ImportFields.Barcode] is not { Length: > 0 } text)
        {
            return;
        }

        var checks = new InputChecks();
        var barcode = Variant.ReadBarcode(text, checks);
        if (checks.Error is { } error)
        {
            work.Fail(line, ImportFields.Barcode, error);
        }
        else if (barcode != variant.Barcode)
        {
            if (!isNew)
            {
                Note(work, line, variant.Product, variant, "Barcode", variant.Barcode, barcode);
            }

            work.Barcodes.Add((line, variant, barcode!));
        }
    }

    private void SetWeight(Work work, Line line, Variant variant, bool isNew)
    {
        if (line[ImportFields.Weight].Length == 0)
        {
            return;
        }

        if (line.NumberOf(ImportFields.Weight, currency) is not { } grams || grams != decimal.Truncate(grams) || grams is <= 0 or > Variant.MaxWeight)
        {
            work.Fail(line, ImportFields.Weight, Error.InvalidField("weight", "The weight is a whole number of grams, at most 1000000."));
        }
        else if (grams != variant.Weight)
        {
            if (!isNew)
            {
                Note(work, line, variant.Product, variant, "Weight", variant.Weight?.ToString(CultureInfo.InvariantCulture), DecimalText.Format(grams));
            }

            variant.ChangeWeight((int)grams);
        }
    }

    /// <summary>Only for what is new. Otherwise importing a file twice would count the goods twice.</summary>
    private void TakeStock(Work work, Line line, ProductType type, Variant variant, bool isNew)
    {
        var (amount, serials) = (line[ImportFields.Stock], line[ImportFields.Serials]);
        if (!work.TakesStock || (amount.Length == 0 && serials.Length == 0))
        {
            return;
        }

        if (!isNew)
        {
            work.Plan.SkippedStock++;
            return;
        }

        if (type.TrackingMode is TrackingMode.None or TrackingMode.Bundle)
        {
            // Files of other systems often have a 0 in every line.
            var field = serials.Length > 0 ? ImportFields.Serials : ImportFields.Stock;
            if (serials.Length > 0 || line.NumberOf(ImportFields.Stock, currency) != 0)
            {
                work.Fail(line, field, Error.InvalidField("stock", "This is made when somebody orders it or a bundle, so it has no stock. Leave the cell empty."));
            }

            return;
        }

        if (type.TrackingMode == TrackingMode.Batch)
        {
            if (serials.Length > 0 || line.NumberOf(ImportFields.Stock, currency) != 0)
            {
                work.Fail(line, ImportFields.Stock, Error.InvalidField("stock", "This product has batches with expiry dates. Import it without stock, and then use the page \"Receive goods\"."));
            }

            return;
        }

        var pieces = type.TrackingMode == TrackingMode.Serial ? serials.Split([';', ',', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) : null;
        var quantity = pieces?.Length ?? line.QuantityOf(type, currency);
        if (pieces is { Length: 0 })
        {
            work.Fail(line, ImportFields.Serials, Error.InvalidField("serials", "Every piece of this product has its own serial number. Write all of them, with semicolons."));
            return;
        }

        if (pieces?.FirstOrDefault(p => p.Length > MostOfSerial) is not null)
        {
            work.Fail(line, ImportFields.Serials, Error.InvalidField("serials", "A serial number can have at most 64 characters."));
            return;
        }

        if (pieces?.CountBy(p => p, StringComparer.OrdinalIgnoreCase).FirstOrDefault(p => p.Value > 1) is { Key: { } twice })
        {
            work.Fail(line, ImportFields.Serials, Error.InvalidField("serials", $"The serial number {twice} is there twice."));
            return;
        }

        if (quantity is null)
        {
            work.Fail(line, ImportFields.Stock, Error.InvalidField("stock", "Nobody can tell which number this is. Write 1500 or 1.5 instead."));
            return;
        }

        var checks = new InputChecks();
        Quantity.Check(checks, quantity == 0 ? 1 : quantity, "stock");
        checks.That(type.Unit != UnitOfMeasure.Piece || pieces is not null || line.IsWhole(ImportFields.Stock, quantity.Value), "stock", "This is counted by pieces, so its stock is a whole number, without dots or commas.");
        if (checks.Error is { } wrong)
        {
            work.Fail(line, ImportFields.Stock, wrong);
            return;
        }

        if (quantity == 0)
        {
            return;
        }

        if (line[ImportFields.Cost].Length == 0 || line.NumberOf(ImportFields.Cost, currency) is not { } cost)
        {
            work.Fail(line, ImportFields.Cost, Error.InvalidField("cost", "Write what one piece cost you, so the profit is right later. It can be 0."));
            return;
        }

        currency.CheckUnitAmount(checks, cost, "cost", "Unit cost");
        if (checks.Error is { } costly)
        {
            work.Fail(line, ImportFields.Cost, costly);
            return;
        }

        work.Plan.Stock.Add(new OpeningStockLine(variant.Id, quantity!.Value, cost, pieces));
        work.Plan.Effects.Add(new ImportEffect(line.Number, variant.Sku, Label(variant.Product, variant), "Stock", null, DecimalText.Format(quantity.Value)));
    }

    private static void Note(Work work, Line line, Product product, Variant variant, string what, string? before, string? after) =>
        work.Plan.Effects.Add(new ImportEffect(line.Number, variant.Sku, Label(product, variant), what, before, after));

    private static string Label(Product product, Variant variant) => product.Type.DescribeOptions(variant.OptionValues) is { Length: > 0 } options ? $"{product.Name} ({options})" : product.Name;

    private static string? HeadingOf(Line line, ProductType type, string field) =>
        field.StartsWith("attributes.", StringComparison.Ordinal) ? type.Attributes.FirstOrDefault(a => a.Key == field["attributes.".Length..])?.Name
        : field.StartsWith("options.", StringComparison.Ordinal) ? type.Options.FirstOrDefault(o => o.Key == field["options.".Length..])?.Name
        : line.HeadingOf(field);

    private sealed record KnownProduct(Guid Id, string Sku, string Name);

    private sealed record KnownVariant(Guid Id, Guid ProductId, string Sku, string? Barcode, bool IsArchived);

    /// <param name="Number">As the spreadsheet counts them.</param>
    private sealed record Line(int Number, SheetRow Cells, IReadOnlyList<string> Fields, IReadOnlyList<string> Headings)
    {
        public bool IsEmpty => Cells.All(c => c.Length == 0);

        public string this[string field] => Fields.Index().Where(f => f.Item == field).Select(f => At(f.Index)).FirstOrDefault() ?? "";

        /// <summary>A real number of a spreadsheet says exactly what it is. A text needs some guessing.</summary>
        public decimal? NumberOf(string field, Currency currency)
        {
            var column = Fields.Index().Where(f => f.Item == field).Select(f => f.Index).FirstOrDefault(-1);
            return column >= 0 && Cells.IsNumber(column) ? decimal.Parse(At(column), CultureInfo.InvariantCulture) : ImportFields.ReadNumber(this[field], currency);
        }

        public decimal? QuantityOf(ProductType type, Currency currency)
        {
            var column = Fields.Index().Where(f => f.Item == ImportFields.Stock).Select(f => f.Index).FirstOrDefault(-1);
            return type.Unit == UnitOfMeasure.Piece || (column >= 0 && Cells.IsNumber(column)) ? NumberOf(ImportFields.Stock, currency) : ImportFields.ReadDivided(this[ImportFields.Stock], currency);
        }

        /// <summary>A cell with the number 5.0 is five, but the text 5.000 can be five thousand.</summary>
        public bool IsWhole(string field, decimal number)
        {
            var column = Fields.Index().Where(f => f.Item == field).Select(f => f.Index).FirstOrDefault(-1);
            return column >= 0 && Cells.IsNumber(column) ? decimal.IsInteger(number) : Quantity.IsWhole(number);
        }

        /// <summary>A column that counts and has more text than one cell can have.</summary>
        public int? TooLong() => Fields.Index().Where(f => f.Item != ImportFields.Nothing && At(f.Index).Length > SheetReader.MostCharacters).Select(f => (int?)f.Index).FirstOrDefault();

        public bool OnlyHasSku => Fields.Index().All(f => f.Item is ImportFields.Nothing or ImportFields.Sku || At(f.Index).Length == 0);

        public string At(int column) => column < Cells.Count ? Cells[column] : "";

        public string? HeadingOf(string field) => Fields.Index().Where(f => f.Item == field).Select(f => Headings[f.Index]).FirstOrDefault();

        public IEnumerable<(string Heading, string Value)> Own() => Fields.Index().Where(f => f.Item == ImportFields.Own && At(f.Index).Length > 0).Select(f => (Headings[f.Index], At(f.Index)));
    }

    /// <summary>What is taken already, in the shop and in the lines above.</summary>
    private sealed class Work(
        ImportPlan plan, IReadOnlyList<ProductType> types, ProductType? usual, List<Category> shelves, List<KnownVariant> variants, HashSet<string> slugs, bool takesStock)
    {
        private readonly HashSet<string> _skus = [.. variants.Select(v => v.Sku)];
        private readonly Dictionary<string, Guid> _barcodes = variants.Where(v => v is { Barcode: not null, IsArchived: false }).ToDictionary(v => v.Barcode!, v => v.Id);

        public ImportPlan Plan => plan;
        public IReadOnlyList<ProductType> Types => types;

        /// <summary>For lines that do not name a type.</summary>
        public ProductType? Usual => usual is { IsArchived: false } ? usual : null;
        public bool TakesStock => takesStock;
        public IEnumerable<string> Skus => _skus;

        public void Fail(Line line, string field, Error error) => plan.Problems.Add(new ImportProblem(line.Number, line.HeadingOf(field), error.Message));

        public bool TakeSku(string sku) => _skus.Add(sku);

        /// <summary>What the file wants. Two products can swap their barcodes, so this is only clear at the end.</summary>
        public List<(Line Line, Variant Variant, string Barcode)> Barcodes { get; } = [];

        public void SettleBarcodes()
        {
            var changing = Barcodes.Select(b => b.Variant.Id).ToHashSet();
            var taken = _barcodes.Where(b => !changing.Contains(b.Value)).Select(b => b.Key).ToHashSet();
            foreach (var (line, variant, barcode) in Barcodes)
            {
                if (!taken.Add(barcode))
                {
                    Fail(line, ImportFields.Barcode, Error.InvalidField("barcode", "Another product has this barcode already."));
                }
                else if (_barcodes.ContainsKey(barcode))
                {
                    variant.ChangeBarcode(null);
                    plan.MovedBarcodes.Add((variant, barcode));
                }
                else
                {
                    variant.ChangeBarcode(barcode);
                }
            }
        }

        public string FreeSlug(string name)
        {
            var slug = ProductSearch.SlugOf(name);
            var free = slug;
            for (var n = 2; !slugs.Add(free); n++)
            {
                free = $"{slug}-{n}";
            }

            return free;
        }

        public string PathOf(Guid? id) => shelves.Find(c => c.Id == id)?.PathIn(shelves) ?? "";

        /// <summary>Makes the category if the shop does not have it yet.</summary>
        public Guid? FindCategory(Line line, ICategoryRepository repository)
        {
            Category? found = null;
            foreach (var name in line[ImportFields.Category].Split(Category.Separator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var parent = found;
                found = shelves.Find(c => c.ParentId == parent?.Id && string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase));
                if (found is null)
                {
                    var created = Category.Create(Guid.CreateVersion7(), name, parent?.Id, shelves.Count, shelves);
                    if (!created.IsSuccess)
                    {
                        Fail(line, ImportFields.Category, created.Error);
                        return null;
                    }

                    found = created.Value;
                    repository.Add(found);
                    shelves.Add(found);
                    plan.NewCategories.Add(found.PathIn(shelves));
                }
            }

            return found?.Id;
        }
    }
}
