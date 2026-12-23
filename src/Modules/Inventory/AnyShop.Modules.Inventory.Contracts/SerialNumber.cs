namespace AnyShop.Modules.Inventory.Contracts;

/// <summary>One piece: a serial number is unique within its variant (rule 3.8).</summary>
public sealed record SerialNumber(Guid VariantId, string Serial)
{
    private const int MaxLength = 64;

    /// <summary>People and scanners write the same number in different ways, so it is stored in one way.</summary>
    public static string Clean(string? serial) => serial?.Trim().ToUpperInvariant() ?? "";

    public static bool IsValid(string? serial) => Clean(serial) is { Length: > 0 and <= MaxLength } clean && !clean.Any(char.IsControl);
}
