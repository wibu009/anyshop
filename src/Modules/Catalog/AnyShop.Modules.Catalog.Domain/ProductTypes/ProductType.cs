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

    /// <summary>Includes archived attributes, so existing products can still show their values.</summary>
    public IReadOnlyList<AttributeDefinition> Attributes { get; private set; } = [];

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
        var dropped = Attributes.Where(old => definition.Attributes.All(a => a.Key != old.Key)).Select(a => a with { IsArchived = true });
        (Name, TrackingMode, IsArchived) = (definition.Name, definition.TrackingMode, false);
        Attributes = [.. definition.Attributes, .. dropped];
    }

    public void Archive() => IsArchived = true;

    public ProductTypeDefinition ToDefinition() => new(Name, TrackingMode, [.. Attributes.Where(a => !a.IsArchived)]);
}
