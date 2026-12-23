namespace AnyShop.Modules.Inventory.Domain.Stock;

public enum MovementReason
{
    Receipt,
    Sale,
    Return,

    /// <summary>Goods got damaged or lost in the shop.</summary>
    WriteOff,

    /// <summary>The difference that a stock count found.</summary>
    Count,
}
