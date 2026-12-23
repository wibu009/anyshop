using AnyShop.Common.Domain;

namespace AnyShop.Modules.Inventory.Application.Units;

public sealed record UnitResponse(
    Guid Id, Guid VariantId, string Serial, Guid LocationId, string Status, decimal UnitCost, decimal? Price, string? Note);
