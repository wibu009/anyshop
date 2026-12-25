using System.Collections.ObjectModel;
using System.Text.Json;
using System.Text.Json.Nodes;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Domain.ProductTypes;

namespace AnyShop.Modules.Catalog.Domain.Products;

public sealed class Product
{
    private readonly List<Variant> _variants = [];

    private Product()
    {
    }

    public Guid Id { get; private set; }
    public Guid ProductTypeId { get; private set; }
    public ProductType Type { get; private set; } = null!;
    public string Name { get; private set; } = null!;

    /// <summary>Where customers and staff look for it. It can be in none.</summary>
    public Guid? CategoryId { get; private set; }

    /// <summary>What the owner typed. The SKUs of the variants start with it.</summary>
    public string Sku { get; private set; } = null!;
    public JsonObject Attributes { get; private set; } = null!;

    /// <summary>For customers of the web shop, in plain text.</summary>
    public string Description { get; private set; } = "";

    /// <summary>The web shop shows it. The counter sells everything.</summary>
    public bool IsOnline { get; private set; }

    /// <summary>How many of each variant customers can order before the goods are there (rule 5.26). Empty for none.</summary>
    public decimal? PreorderMost { get; private set; }

    /// <summary>When the goods should come.</summary>
    public DateOnly? ExpectedOn { get; private set; }

    /// <summary>The pictures, the main one first.</summary>
    public IReadOnlyList<Guid> ImageIds { get; private set; } = [];

    /// <summary>The address in the web shop. It stays when the name changes, so links keep working.</summary>
    public string? Slug { get; private set; }

    /// <summary>What customers find the product by, in plain letters.</summary>
    public string SearchText { get; private set; } = "";

    /// <summary>What customers can filter by.</summary>
    public IReadOnlyList<string> Facets { get; private set; } = [];

    public IReadOnlyCollection<Variant> Variants => _variants;

    /// <summary>Every product has at least one variant (rule 2.1). Options make one for every combination of values.</summary>
    public static Result<Product> Create(
        ProductType type, string? name, IReadOnlyDictionary<string, JsonElement>? attributes,
        IReadOnlyDictionary<string, List<string>>? options, string? sku, string? barcode, decimal? price, Currency currency)
    {
        if (type.IsArchived)
        {
            return ProductTypeErrors.Archived(type.Name);
        }

        var checks = new InputChecks();
        var productName = checks.Text(name, "name", "Name", 200);
        var productSku = checks.Text(sku, "sku", "SKU", Variant.MaxSkuLength).ToUpperInvariant();
        currency.CheckUnitAmount(checks, price, "price", "Price");
        var values = AttributeValues.Validate([.. type.Attributes.Where(a => !a.IsArchived)], attributes, checks);
        var combinations = OptionValues.Combine([.. type.Options.Where(o => !o.IsArchived)], options, checks);
        var variantBarcode = Variant.ReadBarcode(barcode, checks);
        checks.That(variantBarcode is null || combinations.Count == 1, "barcode",
            "Every variant needs its own barcode. Create the product first, then add the barcodes.");
        if (checks.Error is { } error)
        {
            return error;
        }

        var product = new Product
        {
            Id = Guid.CreateVersion7(), ProductTypeId = type.Id, Type = type, Name = productName, Sku = productSku, Attributes = values,
            // Nobody sells an ingredient.
            IsOnline = !type.IsIngredient,
        };
        var added = product.AddVariants(combinations, price!.Value, []);
        if (!added.IsSuccess)
        {
            return added.Error;
        }

        if (variantBarcode is not null)
        {
            product._variants[0].ChangeBarcode(variantBarcode);
        }

        return product;
    }

    /// <summary>Adds the combinations that do not exist yet. Existing variants stay as they are.</summary>
    /// <param name="takenSkus">SKUs of other products that start like this one. Then the new variant gets a number.</param>
    public Result AddVariants(
        IReadOnlyDictionary<string, List<string>>? options, decimal? price, IEnumerable<string> takenSkus, Currency currency)
    {
        if (Type.IsArchived)
        {
            return ProductTypeErrors.Archived(Type.Name);
        }

        var checks = new InputChecks();
        currency.CheckUnitAmount(checks, price, "price", "Price");
        var combinations = OptionValues.Combine([.. Type.Options.Where(o => !o.IsArchived)], options, checks);
        return checks.Error is { } error ? error : AddVariants(combinations, price!.Value, takenSkus);
    }

    public void Change(string name, string description, bool isOnline, IReadOnlyList<Guid> imageIds)
    {
        (Name, Description, IsOnline, ImageIds) = (name, description, isOnline, imageIds);
        UpdateSearch();
    }

    public Result OfferBefore(decimal? most, DateOnly? expectedOn)
    {
        var checks = new InputChecks();
        checks.That(most is null == expectedOn is null, "expectedOn", "Orders before the goods are there need the most pieces and the day on which they should come.");
        checks.That(expectedOn is null or { Year: >= 2000 and <= 2200 }, "expectedOn", "This is not a day on which goods come.");
        if (most is not null)
        {
            Quantity.Check(checks, most, "preorderMost");
            checks.That(Type.Unit != UnitOfMeasure.Piece || Quantity.IsWhole(most.Value), "preorderMost", "This is counted by pieces, so the quantity is a whole number, without dots or commas.");
            // A piece with a serial number is chosen when somebody orders it, and there is none yet.
            checks.That(Type.TrackingMode is TrackingMode.Quantity or TrackingMode.Batch && !Type.IsIngredient, "preorderMost", "Only goods that are counted by quantity can be ordered before they are there.");
        }

        if (checks.Error is { } error)
        {
            return error;
        }

        (PreorderMost, ExpectedOn) = (most, expectedOn);
        return Result.Success;
    }

    public void PutInto(Guid? categoryId) => CategoryId = categoryId;

    /// <summary>The variant with exactly these options.</summary>
    public Variant? FindVariant(IReadOnlyDictionary<string, string> options) => _variants.FirstOrDefault(v => v.HasOptions(options));

    /// <summary>
    /// The variants that these options can mean. Usually it is one or none. If the type does not offer an option any more,
    /// there can be several that only differ in it.
    /// </summary>
    public IReadOnlyList<Variant> FindVariants(IReadOnlyDictionary<string, string> options)
    {
        if (FindVariant(options) is { } exact)
        {
            return [exact];
        }

        var offered = Type.Options.Where(o => !o.IsArchived).Select(o => o.Key).ToList();
        var all = _variants.Where(v => offered.All(key => string.Equals(v.OptionValues.GetValueOrDefault(key), options.GetValueOrDefault(key), StringComparison.OrdinalIgnoreCase))).ToList();
        return all.Where(v => !v.IsArchived).ToList() is [var active] ? [active] : all;
    }

    /// <summary>Changes some attributes. All other ones stay as they are, whatever the type asks for by now.</summary>
    public Result ChangeAttributes(IReadOnlyDictionary<string, JsonElement> changed)
    {
        var asked = Type.Attributes.Where(a => !a.IsArchived && changed.ContainsKey(a.Key)).ToList();
        var checks = new InputChecks();
        var values = AttributeValues.Validate(asked, changed, checks);
        if (checks.Error is { } error)
        {
            return error;
        }

        foreach (var (key, value) in Attributes.Where(a => asked.All(o => o.Key != a.Key)))
        {
            values[key] = value?.DeepClone();
        }

        Attributes = values;
        UpdateSearch();
        return Result.Success;
    }

    /// <param name="slug">One that no other product has.</param>
    public void SetSlug(string slug)
    {
        Slug = slug;
        UpdateSearch();
    }

    private void UpdateSearch() => (SearchText, Facets) = (ProductSearch.TextOf(this), ProductSearch.FacetsOf(this));

    private Result AddVariants(
        IReadOnlyList<IReadOnlyDictionary<string, string>> combinations, decimal price, IEnumerable<string> takenSkus)
    {
        var missing = combinations.Where(c => _variants.All(v => !v.HasOptions(c))).ToList();
        if (missing.Count == 0)
        {
            return ProductErrors.NoNewVariants;
        }

        if (_variants.Count + missing.Count > OptionValues.MaxVariants)
        {
            return ProductErrors.TooManyVariants(OptionValues.MaxVariants);
        }

        var taken = _variants.Select(v => v.Sku).Concat(takenSkus).ToHashSet();
        foreach (var values in missing)
        {
            var sku = OptionValues.Sku(Sku, values, taken);
            taken.Add(sku);
            _variants.Add(new Variant(this, sku, values, price, _variants.Count));
        }

        UpdateSearch();

        return Result.Success;
    }
}
