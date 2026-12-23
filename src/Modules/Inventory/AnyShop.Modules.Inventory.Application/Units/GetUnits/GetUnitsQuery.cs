using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Inventory.Application.Units.GetUnits;

/// <param name="Before">The last piece of the previous page; the next page continues after it.</param>
public sealed record GetUnitsQuery(Guid? VariantId, bool InStockOnly, Guid? Before) : IQuery<IReadOnlyList<UnitResponse>>;
