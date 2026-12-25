namespace AnyShop.Modules.Orders.Application;

/// <summary>What a scale prints on a bag: a barcode with the product and its weight. The till without a connection reads it the same way, in web/src/features/orders/scale-label.ts.</summary>
/// <param name="Product">Its barcode or SKU, with five digits.</param>
/// <param name="Kilograms">Never zero.</param>
internal sealed record ScaleLabel(string Product, decimal Kilograms)
{
    public const string Off = "Off";
    private const int Length = 13;

    /// <returns>Null for every other code.</returns>
    public static ScaleLabel? Read(string code, string prefix) =>
        prefix != Off && code.Length == Length && code.All(char.IsAsciiDigit) && code.StartsWith(prefix, StringComparison.Ordinal) && HasRightEnd(code)
            && decimal.Parse(code[7..12], System.Globalization.CultureInfo.InvariantCulture) is > 0 and var grams ? new ScaleLabel(code[2..7], grams / 1000) : null;

    /// <summary>The last digit follows from the others, as in every EAN-13.</summary>
    private static bool HasRightEnd(string code) => code.Select((c, i) => (c - '0') * (i % 2 == 0 ? 1 : 3)).Sum() % 10 == 0;
}
