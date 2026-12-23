namespace AnyShop.Modules.Inventory.Domain.GoodsReceipts;

public sealed class GoodsReceiptLine
{
    private GoodsReceiptLine()
    {
    }

    public Guid Id { get; private set; }
    public Guid GoodsReceiptId { get; private set; }
    public Guid VariantId { get; private set; }
    public decimal Quantity { get; private set; }
    public decimal UnitCost { get; private set; }

    public static GoodsReceiptLine Create(Guid variantId, decimal quantity, decimal unitCost) =>
        new() { Id = Guid.CreateVersion7(), VariantId = variantId, Quantity = quantity, UnitCost = unitCost };
}
