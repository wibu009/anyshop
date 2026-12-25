using AnyShop.Modules.Identity.Contracts;

namespace AnyShop.Modules.Inventory.Application.Stock.GetStockMovements;

/// <param name="UnitCost">Empty for people who may not see costs.</param>
public sealed record MovementResponse(
    long Id, Guid VariantId, Guid LocationId, decimal Quantity, decimal? UnitCost, string Reason, Guid SourceId,
    DateTimeOffset CreatedAt, ActorResponse Actor, BatchLabel? Batch = null);

/// <param name="ExpiresOn">Null if nobody knows it.</param>
public sealed record BatchLabel(string Code, DateOnly? ExpiresOn);
