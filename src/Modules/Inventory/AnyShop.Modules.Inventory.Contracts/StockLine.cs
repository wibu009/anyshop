using AnyShop.Modules.Catalog.Contracts;

namespace AnyShop.Modules.Inventory.Contracts;

/// <param name="Variant">As returned when the variant was locked.</param>
public sealed record StockLine(VariantInfo Variant, decimal Quantity, decimal UnitCost);
