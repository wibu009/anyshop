using AnyShop.Common.Domain;
using AnyShop.Modules.Catalog.Contracts;

namespace AnyShop.Modules.Inventory.Contracts;

/// <param name="Variant">As returned when the variant was locked.</param>
/// <param name="UnitId">The piece with a serial number. Then the quantity is 1.</param>
public sealed record StockLine(VariantInfo Variant, decimal Quantity, decimal UnitCost, Guid? UnitId = null);
