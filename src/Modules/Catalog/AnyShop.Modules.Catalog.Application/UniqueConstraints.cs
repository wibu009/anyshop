namespace AnyShop.Modules.Catalog.Application;

/// <summary>Constraint names that handlers turn into a message for the user.</summary>
public static class UniqueConstraints
{
    public const string Sku = "ix_variants_sku";
    public const string Barcode = "ix_variants_barcode";
}
