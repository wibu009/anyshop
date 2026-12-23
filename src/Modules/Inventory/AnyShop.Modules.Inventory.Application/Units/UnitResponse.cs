using AnyShop.Common.Application.Access;
using AnyShop.Common.Domain;
using AnyShop.Modules.Inventory.Domain.Stock;

namespace AnyShop.Modules.Inventory.Application.Units;

/// <param name="UnitCost">Empty for people who may not see costs.</param>
public sealed record UnitResponse(
    Guid Id, Guid VariantId, string Serial, Guid LocationId, string Status, decimal? UnitCost, decimal? Price, string? Note)
{
    internal static UnitResponse From(StockUnit u, Access access) =>
        new(u.Id, u.VariantId, u.Serial, u.LocationId, u.Status.ToString(), access.Has(Permission.ViewCosts) ? u.UnitCost : null, u.Price, u.Note);
}
