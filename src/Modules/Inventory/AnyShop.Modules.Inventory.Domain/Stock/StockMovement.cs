using AnyShop.Common.Domain;

namespace AnyShop.Modules.Inventory.Domain.Stock;

/// <summary>One entry of the stock ledger. Rows are only ever added.</summary>
public sealed class StockMovement
{
    private StockMovement()
    {
    }

    public long Id { get; private set; }
    public Guid VariantId { get; private set; }
    public Guid LocationId { get; private set; }

    /// <summary>The piece with a serial number, if the variant has them.</summary>
    public Guid? UnitId { get; private set; }

    /// <summary>The batch, if the variant has them.</summary>
    public Guid? BatchId { get; private set; }

    /// <summary>Negative when goods leave.</summary>
    public decimal Quantity { get; private set; }

    /// <summary>What one piece cost when it moved.</summary>
    public decimal UnitCost { get; private set; }
    public MovementReason Reason { get; private set; }

    /// <summary>The receipt, order, return, write-off or count that caused the movement, depending on the reason.</summary>
    public Guid SourceId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public Actor Actor { get; private set; } = null!;

    public static StockMovement Create(
        Guid variantId, Guid locationId, Guid? unitId, decimal quantity, decimal unitCost, MovementReason reason, Guid sourceId,
        Actor actor, DateTimeOffset now, Guid? batchId = null) =>
        new()
        {
            VariantId = variantId, LocationId = locationId, UnitId = unitId, BatchId = batchId, Quantity = quantity, UnitCost = unitCost,
            Reason = reason, SourceId = sourceId, Actor = actor, CreatedAt = now,
        };
}
