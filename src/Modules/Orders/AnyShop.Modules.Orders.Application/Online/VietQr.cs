using System.Globalization;
using System.Text;
using AnyShop.Common.Domain;

namespace AnyShop.Modules.Orders.Application.Online;

/// <summary>
/// The text of a VietQR code, which Vietnamese banking apps read to fill in a transfer. It follows the EMVCo format:
/// two digits for the field, two for the length, then the value.
/// </summary>
public static class VietQr
{
    /// <returns>Null if the bank code or the currency does not fit.</returns>
    public static string? Create(string? bankCode, string accountNumber, decimal amount, string currency, string message)
    {
        if (bankCode is null || currency != "VND" || amount <= 0 || !decimal.IsInteger(amount) || accountNumber.Length > 19)
        {
            return null;
        }

        var bank = Field("00", bankCode) + Field("01", accountNumber);
        var account = Field("00", "A000000727") + Field("01", bank) + Field("02", "QRIBFTTA");
        var text = Field("00", "01") + Field("01", "12") + Field("38", account) + Field("53", "704") + Field("54", DecimalText.Format(amount))
            + Field("58", "VN") + Field("62", Field("08", message)) + "6304";
        return text + Checksum(text);
    }

    private static string Field(string id, string value) => $"{id}{value.Length:D2}{value}";

    /// <summary>CRC-16/CCITT-FALSE.</summary>
    internal static string Checksum(string text)
    {
        var crc = 0xFFFF;
        foreach (var character in Encoding.ASCII.GetBytes(text))
        {
            crc ^= character << 8;
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (crc & 0x8000) != 0 ? (crc << 1) ^ 0x1021 : crc << 1;
            }

            crc &= 0xFFFF;
        }

        return crc.ToString("X4", CultureInfo.InvariantCulture);
    }
}
