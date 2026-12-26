using AnyShop.Common.Domain;
using AnyShop.Modules.Orders.Domain.Orders;

namespace AnyShop.Modules.Orders.Domain.Pricing;

/// <summary>A product at its current price, before discounts and tax.</summary>
/// <param name="Options">With the names of the extras, because both say which one it is.</param>
/// <param name="UnitPrice">With the prices of the extras.</param>
public sealed record PricedItem(
    Guid VariantId, string ProductName, string Options, string Sku, Guid? UnitId, string? Serial, decimal Quantity, decimal UnitPrice,
    decimal UnitCost, decimal TaxRate, Discount? Discount)
{
    /// <summary>What the quantity and the price are about.</summary>
    public UnitOfMeasure Unit { get; init; }

    /// <summary>How long the shop repairs it for free (rule 7.11).</summary>
    public int WarrantyMonths { get; init; }

    /// <summary>What the rules of the shop take off the whole line. Discounts of the cashier come after it.</summary>
    public decimal RuleDiscount { get; init; }

    public IReadOnlyList<LineExtra> Extras { get; init; } = [];

    /// <summary>What one piece is made of. The unit cost contains it.</summary>
    public IReadOnlyList<LineIngredient> Ingredients { get; init; } = [];

    /// <summary>What the customer asks for, such as "not too hot".</summary>
    public string? Note { get; init; }
}
