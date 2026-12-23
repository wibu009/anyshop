namespace AnyShop.Modules.Catalog.Contracts;

/// <param name="Options">For people, for example <c>Size: M, Color: Red</c>. Empty if the product has no options.</param>
/// <param name="TaxRate">A percentage. A setting of the shop says whether prices contain it (rule 1.4).</param>
/// <param name="HasSerials">Every piece has its own serial number and cost.</param>
/// <param name="IsOnline">Customers of the web shop see the product.</param>
/// <param name="IsArchived">No longer bought in. What is left can still be sold and returned.</param>
public sealed record VariantInfo(
    Guid Id, string ProductName, string Sku, decimal Price, decimal AverageCost, string Options, decimal TaxRate, bool HasSerials,
    bool IsArchived, bool IsOnline)
{
    /// <summary>The product with its options, for messages.</summary>
    public string Label => Options.Length > 0 ? $"{ProductName} ({Options})" : ProductName;
}
