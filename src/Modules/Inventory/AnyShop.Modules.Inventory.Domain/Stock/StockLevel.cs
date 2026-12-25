namespace AnyShop.Modules.Inventory.Domain.Stock;

/// <summary>The sums of the ledger and of the active reservations, kept for speed. They can always be rebuilt (rule 3.1).</summary>
public sealed class StockLevel
{
    private StockLevel()
    {
    }

    public Guid VariantId { get; private set; }
    public Guid LocationId { get; private set; }
    public decimal OnHand { get; private set; }

    /// <summary>The part of the goods that online orders hold.</summary>
    public decimal Reserved { get; private set; }

    /// <summary>
    /// What can still be sold. Negative if goods that an order holds turned out to be broken or lost.
    /// </summary>
    public decimal Available => OnHand - Reserved;

    public static StockLevel Empty(Guid variantId, Guid locationId) => new() { VariantId = variantId, LocationId = locationId };

    public void Add(decimal quantity) => OnHand += quantity;

    /// <summary>Refuses to go below zero (rule 3.4).</summary>
    /// <param name="expired">What is there and must not be sold.</param>
    /// <param name="leaveReserved">Sales leave the goods of online orders alone. Broken and lost goods are gone in any case.</param>
    public bool TryRemove(decimal quantity, bool leaveReserved, decimal expired = 0)
    {
        if ((leaveReserved ? Available : OnHand) - expired < quantity)
        {
            return false;
        }

        OnHand -= quantity;
        return true;
    }

    /// <summary>The goods are gone, whatever the books say (rule 8.2).</summary>
    public void RemoveInAnyCase(decimal quantity) => OnHand -= quantity;

    /// <param name="beyond">How many orders can hold in all before the goods are there.</param>
    public bool TryReserve(decimal quantity, decimal expired = 0, decimal beyond = 0)
    {
        if (Available - expired + beyond < quantity)
        {
            return false;
        }

        Reserved += quantity;
        return true;
    }

    public void Release(decimal quantity) => Reserved -= quantity;
}
