using AnyShop.Common.Domain;

namespace AnyShop.Modules.Inventory.Contracts;

/// <param name="Price">The price of this piece, if it differs from the price of its variant (rule 2.3).</param>
public sealed record UnitInfo(Guid Id, Guid VariantId, string Serial, decimal UnitCost, decimal? Price);
