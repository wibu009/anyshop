using System.Globalization;

namespace AnyShop.Common.Domain;

public static class DecimalText
{
    /// <summary>Drops trailing zeros, so 80000.0000 from the database reads 80000.</summary>
    public static string Format(decimal value) =>
        value.ToString("0.############################", CultureInfo.InvariantCulture);
}
