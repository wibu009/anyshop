using AnyShop.Common.Domain;
using AnyShop.Modules.Inventory.Domain.Stock;

namespace AnyShop.Modules.Inventory.Application.Units;

public sealed record UnitResponse(
    Guid Id, Guid VariantId, string Serial, Guid LocationId, string Status, decimal UnitCost, decimal? Price, string? Note)
{
    internal static UnitResponse From(StockUnit u) =>
        new(u.Id, u.VariantId, u.Serial, u.LocationId, u.Status.ToString(), u.UnitCost, u.Price, u.Note);
}
