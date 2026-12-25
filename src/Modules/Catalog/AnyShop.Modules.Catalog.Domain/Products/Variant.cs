using System.Collections.ObjectModel;
using AnyShop.Common.Domain;

namespace AnyShop.Modules.Catalog.Domain.Products;

public sealed class Variant
{
    public const int MaxSkuLength = 64;
    public const int MaxWeight = 1_000_000;

    private Variant()
    {
    }

    internal Variant(Product product, string sku, IReadOnlyDictionary<string, string> optionValues, decimal price, int position)
    {
        Id = Guid.CreateVersion7();
        ProductId = product.Id;
        Product = product;
        Sku = sku;
        OptionValues = optionValues;
        Price = price;
        Position = position;
    }

    public Guid Id { get; private set; }
    public Guid ProductId { get; private set; }
    public Product Product { get; private set; } = null!;
    public string Sku { get; private set; } = null!;

    /// <summary>Points to at most one active variant (rule 2.6).</summary>
    public string? Barcode { get; private set; }

    /// <summary>What one piece weighs with its box, in grams. Carriers charge by weight. Empty if nobody knows it.</summary>
    public int? Weight { get; private set; }

    /// <summary>The value of each option by its key, such as size M.</summary>
    public IReadOnlyDictionary<string, string> OptionValues { get; private set; } = ReadOnlyDictionary<string, string>.Empty;
    public decimal Price { get; private set; }

    /// <summary>The order in which people entered them, such as S, M, L.</summary>
    public int Position { get; private set; }

    /// <summary>
    /// Moving average cost of one piece across the shop (rule 4.2). Inventory keeps it up to date. Pieces with a
    /// serial number have their own cost instead.
    /// </summary>
    public decimal AverageCost { get; private set; }

    /// <summary>No longer bought in. What is left can still be sold and returned.</summary>
    public bool IsArchived { get; private set; }

    /// <returns>The clean barcode, or null if there is none.</returns>
    public static string? ReadBarcode(string? barcode, InputChecks checks)
    {
        var text = barcode?.Trim();
        checks.That(text is null || (text.Length <= 64 && !text.Any(c => char.IsWhiteSpace(c) || char.IsControl(c))), "barcode",
            "A barcode can have at most 64 characters and no spaces.");
        return string.IsNullOrEmpty(text) ? null : text;
    }

    /// <summary>Later sales use the new price. Past order lines keep their copy.</summary>
    public void ChangePrice(decimal price) => Price = price;

    /// <summary>Only before the variant is saved for the first time. Later, orders and labels know the old one.</summary>
    public void ChooseSku(string sku) => Sku = sku;

    public void ChangeAverageCost(decimal averageCost) => AverageCost = averageCost;

    public void ChangeBarcode(string? barcode) => Barcode = barcode;

    public static void CheckWeight(int? weight, InputChecks checks) =>
        checks.That(weight is null or (> 0 and <= MaxWeight), "weight", "The weight is a whole number of grams, at most 1000000.");

    public void ChangeWeight(int? weight) => Weight = weight;

    public void Archive() => IsArchived = true;

    public void Restore() => IsArchived = false;

    internal bool HasOptions(IReadOnlyDictionary<string, string> values) =>
        OptionValues.Count == values.Count
        && values.All(v => OptionValues.TryGetValue(v.Key, out var own) && string.Equals(own, v.Value, StringComparison.OrdinalIgnoreCase));
}
