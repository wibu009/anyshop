namespace AnyShop.Modules.Inventory.Domain.Stock;

/// <summary>A piece is in one state at a time (rule 3.8). More states arrive with reservations and transfers.</summary>
public enum UnitStatus
{
    InStock,
    Sold,
    Damaged,
    Lost,
}
