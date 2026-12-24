namespace AnyShop.Modules.Inventory.Domain.Transfers;

public sealed class StockTransferLine
{
    private StockTransferLine()
    {
    }

    public Guid Id { get; private set; }
    public Guid StockTransferId { get; private set; }
    public Guid VariantId { get; private set; }

    /// <summary>The piece with a serial number, if the variant has them.</summary>
    public Guid? UnitId { get; private set; }
    public decimal Quantity { get; private set; }

    /// <summary>Empty until somebody receives the goods.</summary>
    public decimal? Arrived { get; private set; }

    public static StockTransferLine Create(Guid variantId, Guid? unitId, decimal quantity) =>
        new() { Id = Guid.CreateVersion7(), VariantId = variantId, UnitId = unitId, Quantity = quantity };

    public void Receive(decimal arrived) => Arrived = arrived;
}
