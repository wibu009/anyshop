namespace AnyShop.Modules.Inventory.Application;

/// <summary>Constraint names that handlers turn into a message for the user.</summary>
public static class UniqueConstraints
{
    public const string LocationName = "ix_locations_name";
    public const string LocationId = "pk_locations";
    public const string OpenCount = "ix_stock_counts_open_location";
}
