using AnyShop.Common.Domain;

namespace AnyShop.Modules.Inventory.Domain.WriteOffs;

public sealed class StockWriteOffLine
{
    private StockWriteOffLine()
    {
    }

    public Guid Id { get; private set; }
    public Guid StockWriteOffId { get; private set; }
    public Guid VariantId { get; private set; }
    public Guid? UnitId { get; private set; }
    public decimal Quantity { get; private set; }
    public decimal UnitCost { get; private set; }

    public static StockWriteOffLine Create(Guid variantId, Guid? unitId, decimal quantity, decimal unitCost) =>
        new() { Id = Guid.CreateVersion7(), VariantId = variantId, UnitId = unitId, Quantity = quantity, UnitCost = unitCost };
}
