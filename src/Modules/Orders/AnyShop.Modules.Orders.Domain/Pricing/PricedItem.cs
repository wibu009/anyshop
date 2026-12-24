using AnyShop.Common.Domain;

namespace AnyShop.Modules.Orders.Domain.Pricing;

/// <summary>A product at its current price, before discounts and tax.</summary>
public sealed record PricedItem(
    Guid VariantId, string ProductName, string Options, string Sku, Guid? UnitId, string? Serial, decimal Quantity, decimal UnitPrice,
    decimal UnitCost, decimal TaxRate, Discount? Discount)
{
    /// <summary>What the rules of the shop take off the whole line. Discounts of the cashier come after it.</summary>
    public decimal RuleDiscount { get; init; }
}
