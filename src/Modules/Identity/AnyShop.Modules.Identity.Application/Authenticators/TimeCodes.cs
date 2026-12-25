using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace AnyShop.Modules.Identity.Application.Authenticators;

/// <summary>The codes of authenticator apps: RFC 6238 with 6 digits and 30 seconds, which every app understands.</summary>
internal static class TimeCodes
{
    public const int KeyLength = 20;
    public const int Digits = 6;
    private const int Seconds = 30;
    private const string Letters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

    /// <summary>The clock of a phone can be a little wrong, and typing takes time, so the codes next to the current one count too.</summary>
    /// <param name="after">Codes up to this step were used.</param>
    /// <returns>The step of the code, or null if it does not count.</returns>
    public static long? FindStep(byte[] key, string code, DateTimeOffset now, long after)
    {
        var current = now.ToUnixTimeSeconds() / Seconds;
        for (var step = current - 1; step <= current + 1; step++)
        {
            if (step > after && CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Create(key, step)), Encoding.UTF8.GetBytes(code)))
            {
                return step;
            }
        }

        return null;
    }

    [SuppressMessage("Security", "CA5350", Justification = "The apps only know SHA-1, and its weakness does not matter in an HMAC.")]
    public static string Create(byte[] key, long step)
    {
        Span<byte> counter = stackalloc byte[sizeof(long)];
        BinaryPrimitives.WriteInt64BigEndian(counter, step);
        var hash = HMACSHA1.HashData(key, counter);
        var number = BinaryPrimitives.ReadInt32BigEndian(hash.AsSpan(hash[^1] & 15)) & int.MaxValue;
        return (number % 1_000_000).ToString("D6", CultureInfo.InvariantCulture);
    }

    /// <summary>Base32, which people can type if the camera does not work.</summary>
    /// <param name="bytes">A multiple of 5, so nothing has to be filled up.</param>
    public static string ToText(byte[] bytes)
    {
        var text = new StringBuilder(bytes.Length * 8 / 5);
        for (var bit = 0; bit < bytes.Length * 8; bit += 5)
        {
            var pair = (bytes[bit / 8] << 8) | (bit / 8 + 1 < bytes.Length ? bytes[(bit / 8) + 1] : 0);
            text.Append(Letters[(pair >> (11 - (bit % 8))) & 31]);
        }

        return text.ToString();
    }
}
