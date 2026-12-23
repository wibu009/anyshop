namespace AnyShop.Modules.Inventory.Domain.Stock;

/// <summary>The sum of the ledger per variant and location, kept for speed. It can always be rebuilt.</summary>
public sealed class StockLevel
{
    private StockLevel()
    {
    }

    public Guid VariantId { get; private set; }
    public Guid LocationId { get; private set; }
    public decimal OnHand { get; private set; }

    public static StockLevel Empty(Guid variantId, Guid locationId) => new() { VariantId = variantId, LocationId = locationId };

    public void Add(decimal quantity) => OnHand += quantity;

    /// <summary>Refuses to go below zero (rule 3.4).</summary>
    public bool TryRemove(decimal quantity)
    {
        if (OnHand < quantity)
        {
            return false;
        }

        OnHand -= quantity;
        return true;
    }
}
