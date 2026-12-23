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
    public string Name { get; private set; } = null!;
    public JsonObject Attributes { get; private set; } = null!;
    public IReadOnlyCollection<Variant> Variants => _variants;

    /// <summary>Every product has at least one variant (rule 2.1). Until options exist, it has exactly one.</summary>
    public static Result<Product> Create(
        ProductType type, string? name, IReadOnlyDictionary<string, JsonElement>? attributes, string? sku, decimal? price,
        Currency currency)
    {
        if (type.IsArchived)
        {
            return ProductTypeErrors.Archived(type.Name);
        }

        var checks = new InputChecks();
        var productName = checks.Text(name, "name", "Name", 200);
        var variantSku = checks.Text(sku, "sku", "SKU", 64).ToUpperInvariant();
        currency.CheckUnitAmount(checks, price, "price", "Price");
        var values = AttributeValues.Validate([.. type.Attributes.Where(a => !a.IsArchived)], attributes, checks);
        if (checks.Error is { } error)
        {
            return error;
        }

        var product = new Product { Id = Guid.CreateVersion7(), ProductTypeId = type.Id, Name = productName, Attributes = values };
        product._variants.Add(new Variant(product, variantSku, price!.Value));
        return product;
    }
}
