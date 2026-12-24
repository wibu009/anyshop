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

    private static readonly Error NoFile = Error.InvalidField("file", "Choose a file.");
    private static readonly Error Unreadable = Error.InvalidField("file", "This is not an xlsx file, and not a text with commas either. If the letters are wrong, save it as \"CSV UTF-8\" or as xlsx.");
    private static readonly Error TooLong = Error.InvalidField("file", "The file has more than 5000 lines. Split it into several files.");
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
            await unitOfWork.LockAsync(CategoryLock.Key, ct);
            await unitOfWork.LockAsync("product-slug", ct);
        }

        var allTypes = await types.GetAllAsync(ct);
        var own = allTypes.SelectMany(t => t.Options.Select(o => o.Name).Concat(t.Options.Select(o => o.Key)).Concat(t.Attributes.Select(a => a.Name)).Concat(t.Attributes.Select(a => a.Key))).Select(PlainLetters.ToCode).ToHashSet();
        var guess = ImportFields.Guess(top.Item, own);
        var fields = top.Item.Select((_, i) => chosen is null ? guess[i] : chosen.GetValueOrDefault(i, ImportFields.Nothing)).ToList();
        var lines = rows.Skip(top.Index + 1).Select((cells, i) => new Line(top.Index + i + 2, cells, fields, top.Item)).Where(l => !l.IsEmpty).ToList();
        var plan = new ImportPlan([.. top.Item.Select((heading, i) => new ImportColumn(i, heading, fields[i], lines.Select(l => l.At(i)).FirstOrDefault(v => v.Length > 0)))]) { Lines = lines.Count };
        if (lines.Count == 0)
        {
            return Empty;
        }

        var known = await db.Query<Product>().Select(p => new KnownProduct(p.Id, p.Sku, p.Name)).ToListAsync(ct);
        var variants = await db.Query<Variant>().Select(v => new KnownVariant(v.Id, v.ProductId, v.Sku, v.Barcode, v.IsArchived)).ToListAsync(ct);
        var work = new Work(plan, allTypes, allTypes.FirstOrDefault(t => t.Id == typeId), [.. await categories.GetAllAsync(ct)], variants, [.. await products.GetSlugsAsync(ct)], takesStock);
        var groups = new List<(string Sku, List<Line> Lines, Guid? ProductId)>();
        foreach (var group in lines.Select(l => (Line: l, Sku: SkuOf(l))).GroupBy(l => l.Sku))
        {
            if (group.Key.Length == 0)
            {
                foreach (var (line, _) in group)
                {
                    work.Fail(line, ImportFields.Name, Error.InvalidField("name", "Every line needs a name or a SKU."));
                }

                continue;
            }

            var sameLines = group.Select(g => g.Line).ToList();
            var same = known.Where(p => p.Sku == group.Key).ToList();
            if (same.Count > 1 && sameLines[0][ImportFields.Name] is { Length: > 0 } name)
            {
                same = [.. same.Where(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase))];
            }

            if (same.Count > 1)
            {
                work.Fail(sameLines[0], ImportFields.Sku, Error.InvalidField("sku", "Several products have this SKU, so nobody knows which one is meant."));
                continue;
            }

            groups.Add((group.Key, sameLines, same.FirstOrDefault()?.Id ?? variants.Find(v => v.Sku == group.Key)?.ProductId));
        }

        var loaded = (await products.LoadAsync([.. groups.Select(g => g.ProductId).OfType<Guid>().Distinct()], isLocked, ct)).ToDictionary(p => p.Id);
        foreach (var (sku, same, productId) in groups)
        {
            if (productId is { } id)
            {
                Change(work, loaded[id], sku, same);
            }
            else
            {
                Create(work, sku, same);
            }
        }

        return plan;
    }

    /// <summary>A shop without SKUs still gets the same product when it imports the file again.</summary>
    private static string SkuOf(Line line)
    {
        var sku = line[ImportFields.Sku] is { Length: > 0 } own ? own : line[ImportFields.Barcode] is { Length: > 0 } barcode ? barcode : PlainLetters.ToCode(line[ImportFields.Name]);
        return sku.ToUpperInvariant();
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

        var (attributes, options) = ReadOwn(work, first, type);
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
            if (!work.TakeSku(variant.Sku))
            {
                work.Fail(line, ImportFields.Sku, Error.InvalidField("sku", "Another product has this SKU already."));
            }

            SetBarcode(work, line, variant, isNew: true);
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

    private void Change(Work work, Product product, string sku, List<Line> lines)
    {
        var (effects, type) = (work.Plan.Effects.Count, product.Type);
        Describe(work, product, lines, isNew: false);
        foreach (var line in lines)
        {
            var (_, options) = ReadOwn(work, line, type);
            var bySku = product.Sku == sku ? null : product.Variants.FirstOrDefault(v => v.Sku == sku);
            var variant = options.Count == 0 && bySku is not null ? bySku : product.FindVariant(options);
            if (variant is null && options.Count == 0)
            {
                work.Fail(line, ImportFields.Sku, Error.InvalidField("sku", "This product has several variants. Say which one, for example with its size."));
                continue;
            }

            var isNew = variant is null;
            if (variant is null)
            {
                if (!AddVariant(work, product, line, options))
                {
                    continue;
                }

                variant = product.FindVariant(options)!;
                work.TakeSku(variant.Sku);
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

    /// <summary>What all variants of a product have in common. An empty cell changes nothing.</summary>
    private void Describe(Work work, Product product, List<Line> lines, bool isNew)
    {
        // The first line that says something about it. Most systems repeat it on every line, and some only write it once.
        Line? With(string field) => lines.Find(l => l[field].Length > 0);
        if (lines.Find(l => l[ImportFields.Name].Length > 0 && !string.Equals(l[ImportFields.Name], With(ImportFields.Name)![ImportFields.Name], StringComparison.Ordinal)) is { } other)
        {
            work.Fail(other, ImportFields.Name, Error.InvalidField("name", "Another line has the same SKU and another name."));
        }

        var checks = new InputChecks();
        var name = With(ImportFields.Name) is { } named ? checks.Text(named[ImportFields.Name], "name", "Name", 200) : product.Name;
        var description = With(ImportFields.Description) is { } described ? checks.Text(described[ImportFields.Description], "description", "The description", 5000) : product.Description;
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
            foreach (var line in lines)
            {
                ChangeAttributes(work, product, line);
            }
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

    private static void ChangeAttributes(Work work, Product product, Line line)
    {
        // Mistakes in options are found where the variant is.
        var (attributes, _) = ReadOwn(work, line, product.Type, isSilent: true);
        foreach (var (key, value) in attributes)
        {
            var before = product.Attributes[key]?.ToString() ?? "";
            var changed = product.ChangeAttributes(new Dictionary<string, JsonElement> { [key] = value });
            var name = product.Type.Attributes.First(a => a.Key == key).Name;
            if (!changed.IsSuccess)
            {
                work.Plan.Problems.Add(new ImportProblem(line.Number, name, changed.Error.Message));
            }
            else if (product.Attributes[key]?.ToString() is { } after && after != before)
            {
                work.Plan.Effects.Add(new ImportEffect(line.Number, product.Sku, product.Name, name, before, after, IsOwn: true));
            }
        }
    }

    private bool AddVariant(Work work, Product product, Line line, Dictionary<string, string> options)
    {
        if (product.FindVariant(options) is not null)
        {
            work.Fail(line, ImportFields.Sku, Error.InvalidField("sku", "Another line has the same product with the same options."));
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

        if (ImportFields.ReadNumber(text, currency) is { } price)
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
            if (!work.TakeBarcode(barcode!, variant))
            {
                work.Fail(line, ImportFields.Barcode, Error.InvalidField("barcode", "Another product has this barcode already."));
                return;
            }

            if (!isNew)
            {
                Note(work, line, variant.Product, variant, "Barcode", variant.Barcode, barcode);
            }

            variant.ChangeBarcode(barcode);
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

        var pieces = type.TrackingMode == TrackingMode.Serial ? serials.Split([';', ',', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) : null;
        var quantity = pieces?.Length ?? ImportFields.ReadNumber(amount, currency);
        if (pieces is { Length: 0 })
        {
            work.Fail(line, ImportFields.Serials, Error.InvalidField("serials", "Every piece of this product has its own serial number. Write all of them, with semicolons."));
            return;
        }

        var checks = new InputChecks();
        Quantity.Check(checks, quantity == 0 ? 1 : quantity, "stock");
        if (checks.Error is { } wrong)
        {
            work.Fail(line, ImportFields.Stock, wrong);
            return;
        }

        if (quantity == 0)
        {
            return;
        }

        if (line[ImportFields.Cost].Length == 0 || ImportFields.ReadNumber(line[ImportFields.Cost], currency) is not { } cost)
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
    private sealed record Line(int Number, IReadOnlyList<string> Cells, IReadOnlyList<string> Fields, IReadOnlyList<string> Headings)
    {
        public bool IsEmpty => Cells.All(c => c.Length == 0);

        public string this[string field] => Fields.Index().Where(f => f.Item == field).Select(f => At(f.Index)).FirstOrDefault() ?? "";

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

        public bool TakeBarcode(string barcode, Variant variant)
        {
            if (_barcodes.TryGetValue(barcode, out var owner))
            {
                return owner == variant.Id;
            }

            if (variant.Barcode is not null)
            {
                _barcodes.Remove(variant.Barcode);
            }

            _barcodes[barcode] = variant.Id;
            return true;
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
