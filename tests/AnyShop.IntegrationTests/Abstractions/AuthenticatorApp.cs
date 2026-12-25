using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;

namespace AnyShop.IntegrationTests.Abstractions;

/// <summary>Plays an app such as Google Authenticator. Written from RFC 6238 and not from the code of the shop.</summary>
public sealed class AuthenticatorApp(string key, TimeProvider clock)
{
    /// <param name="later">In periods of 30 seconds.</param>
    public string Code(int later = 0) => LastCode = CodeAt(Decode(key), clock.GetUtcNow().ToUnixTimeSeconds() + (30 * later));

    /// <summary>The one that somebody typed last. The app may show a new one by now.</summary>
    public string LastCode { get; private set; } = "";

    public static string CodeAt(byte[] key, long seconds)
    {
        var counter = new byte[8];
        BinaryPrimitives.WriteInt64BigEndian(counter, seconds / 30);
        var hash = HMACSHA1.HashData(key, counter);
        var at = hash[19] & 0xf;
        var number = ((hash[at] & 0x7f) << 24) | (hash[at + 1] << 16) | (hash[at + 2] << 8) | hash[at + 3];
        return (number % 1_000_000).ToString("D6", CultureInfo.InvariantCulture);
    }

    private static byte[] Decode(string text)
    {
        var bits = string.Concat(text.Select(c => Convert.ToString("ABCDEFGHIJKLMNOPQRSTUVWXYZ234567".IndexOf(c), 2).PadLeft(5, '0')));
        return [.. Enumerable.Range(0, bits.Length / 8).Select(i => Convert.ToByte(bits.Substring(i * 8, 8), 2))];
    }
}
