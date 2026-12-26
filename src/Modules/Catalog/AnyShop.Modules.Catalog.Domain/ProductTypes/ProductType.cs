using System.Collections.ObjectModel;
using AnyShop.Common.Domain;

namespace AnyShop.Modules.Catalog.Domain.ProductTypes;

/// <summary>
/// A product type in use. Only publishing a configuration changes it. Products refer to it, so it is archived
/// and never deleted (rule 2.5).
/// </summary>
public sealed class ProductType
{
    private ProductType()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>The key of this type in the configuration.</summary>
    public string Key { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public TrackingMode TrackingMode { get; private set; }

    /// <summary>What quantities, prices and costs are about (rule 2.4).</summary>
    public UnitOfMeasure Unit { get; private set; }

    /// <summary>How long the shop repairs a piece for free (rule 7.11). An order copies it. 0 for no warranty.</summary>
    public int WarrantyMonths { get; private set; }

    /// <summary>The tax percentage. Orders copy it when they are sold.</summary>
    public decimal TaxRate { get; private set; }

    /// <summary>Includes archived attributes, so existing products can still show their values.</summary>
    public IReadOnlyList<AttributeDefinition> Attributes { get; private set; } = [];

    /// <summary>Includes archived options, so existing variants can still show their values.</summary>
    public IReadOnlyList<OptionDefinition> Options { get; private set; } = [];

    /// <summary>What customers choose while buying. Orders copy it, so nothing here has to be kept for them.</summary>
    public IReadOnlyList<ExtraGroup> Extras { get; private set; } = [];

    /// <summary>Only used to make other things, such as milk. Nobody sells it (rule 2.15).</summary>
    public bool IsIngredient { get; private set; }

    /// <summary>No new products of this type. Existing products can still be received, sold and returned.</summary>
    public bool IsArchived { get; private set; }

    public static ProductType Create(string key, ProductTypeDefinition definition)
    {
        var type = new ProductType { Id = Guid.CreateVersion7(), Key = key };
        type.Apply(definition);
        return type;
    }

    public void Apply(ProductTypeDefinition definition)
    {
        var attributes = Attributes.Where(old => definition.Attributes.All(a => a.Key != old.Key)).Select(a => a with { IsArchived = true });
        var options = Options.Where(old => definition.Options.All(o => o.Key != old.Key)).Select(o => o with { IsArchived = true });
        (Name, TrackingMode, Unit, WarrantyMonths, TaxRate, IsIngredient, IsArchived) = (definition.Name, definition.TrackingMode, definition.Unit, definition.WarrantyMonths, definition.TaxRate, definition.IsIngredient, false);
        Attributes = [.. definition.Attributes, .. attributes];
        Options = [.. definition.Options, .. options];
        Extras = definition.Extras;
    }

    public void Archive() => IsArchived = true;

    public ProductTypeDefinition ToDefinition() =>
        new(Name, TrackingMode, TaxRate, [.. Attributes.Where(a => !a.IsArchived)], [.. Options.Where(o => !o.IsArchived)], Extras, IsIngredient, Unit, WarrantyMonths);

    /// <summary>For people, in the order of the type: <c>Size: M, Color: Red</c>.</summary>
    public string DescribeOptions(IReadOnlyDictionary<string, string> values) =>
        string.Join(", ", Options.Where(o => values.ContainsKey(o.Key)).Select(o => $"{o.Name}: {values[o.Key]}"));
}
