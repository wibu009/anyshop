using AnyShop.Common.Domain;
using AnyShop.Modules.Catalog.Contracts;

namespace AnyShop.Modules.Inventory.Contracts;

/// <param name="Variant">As returned when the variant was locked.</param>
/// <param name="UnitId">The piece with a serial number. Then the quantity is 1.</param>
public sealed record StockLine(VariantInfo Variant, decimal Quantity, decimal UnitCost, Guid? UnitId = null)
{
    /// <summary>Which batch the goods that arrive belong to.</summary>
    public Lot? Lot { get; init; }

    /// <summary>
    /// The goods are gone already since then: a carrier has them, or guests have eaten them. Nothing is refused because of a
    /// date, and what expires first on that day is what left.
    /// </summary>
    public DateTimeOffset? GoneSince { get; init; }

    /// <summary>How many orders can hold in all before the goods are there (rule 5.26).</summary>
    public decimal Beyond { get; init; }

    /// <summary>The batch that somebody took them from. Without it, what expires first leaves first.</summary>
    public Guid? BatchId { get; init; }
}
