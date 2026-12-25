namespace AnyShop.Modules.Inventory.Contracts;

/// <summary>Goods that were made together, as it says on the box (rule 2.16).</summary>
/// <param name="Code">Empty if the box has none.</param>
/// <param name="ExpiresOn">The last day on which somebody may sell them.</param>
public sealed record Lot(string Code, DateOnly ExpiresOn)
{
    /// <summary>For goods that left the stock without ever having arrived. The next goods that arrive fill the gap.</summary>
    public static Lot Unknown { get; } = new("", DateOnly.MaxValue);
}
