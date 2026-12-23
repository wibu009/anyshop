using AnyShop.Common.Domain;

namespace AnyShop.Modules.Inventory.Domain.Stock;

/// <summary>
/// Goods that an online order holds until they are handed over (rule 5.3). The active ones of a product add up to
/// the reserved quantity of its stock level.
/// </summary>
public sealed class StockReservation
{
    private StockReservation()
    {
    }

    public Guid Id { get; private set; }
    public Guid OrderId { get; private set; }
    public Guid VariantId { get; private set; }
    public Guid LocationId { get; private set; }

    /// <summary>The piece with a serial number, if the variant has them.</summary>
    public Guid? UnitId { get; private set; }
    public decimal Quantity { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>When the goods were handed over, or when the order gave them up.</summary>
    public DateTimeOffset? ClosedAt { get; private set; }

    public static StockReservation Create(Guid orderId, Guid variantId, Guid locationId, Guid? unitId, decimal quantity, DateTimeOffset now) =>
        new()
        {
            Id = Guid.CreateVersion7(), OrderId = orderId, VariantId = variantId, LocationId = locationId, UnitId = unitId, Quantity = quantity,
            CreatedAt = now,
        };

    public void Close(DateTimeOffset now) => ClosedAt = now;
}
