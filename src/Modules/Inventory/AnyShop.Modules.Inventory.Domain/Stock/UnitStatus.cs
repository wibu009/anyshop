namespace AnyShop.Modules.Inventory.Domain.Stock;

/// <summary>A piece is in one state at a time (rule 3.8). More states arrive with transfers.</summary>
public enum UnitStatus
{
    InStock,

    /// <summary>In the shop, but an online order holds it.</summary>
    Reserved,
    Sold,
    Damaged,
    Lost,

    /// <summary>The supplier has it again.</summary>
    SentBack,
}
