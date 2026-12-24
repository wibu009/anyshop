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

    /// <summary>To or from another location of the shop. The shop as a whole has the same goods as before.</summary>
    Transfer,

    /// <summary>Goods went back to the supplier.</summary>
    SupplierReturn,
}
