using AnyShop.Modules.Identity.Contracts;

namespace AnyShop.Modules.Inventory.Application.Stock.GetStockMovements;

public sealed record MovementResponse(
    long Id, Guid VariantId, Guid LocationId, decimal Quantity, decimal UnitCost, string Reason, Guid SourceId,
    DateTimeOffset CreatedAt, ActorResponse Actor);
