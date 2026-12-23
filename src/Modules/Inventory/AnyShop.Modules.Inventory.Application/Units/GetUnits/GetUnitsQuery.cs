using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Inventory.Application.Units.GetUnits;

/// <param name="Before">The last piece of the previous page; the next page continues after it.</param>
[Requires(Permission.Sell, Permission.TakeReturns, Permission.ManageProducts, Permission.AdjustStock, Permission.ReceiveGoods)]
public sealed record GetUnitsQuery(Guid? VariantId, bool InStockOnly, Guid? Before) : IQuery<IReadOnlyList<UnitResponse>>;
