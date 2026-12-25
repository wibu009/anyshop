using System.Buffers.Binary;
using System.Collections.Frozen;
using System.Security.Cryptography;
using System.Text;

namespace AnyShop.Modules.Identity.Domain.Users;

/// <summary>
/// The 20,000 most common leaked passwords of 10 letters or more and the 10,000 most common words in shorter ones, from
/// the list "xato-net-10-million-passwords" of SecLists (MIT). The file holds the first 8 bytes of the SHA-256 of each,
/// because nobody needs to read such a list.
/// </summary>
internal static class CommonPasswords
{
    private static readonly Lazy<FrozenSet<ulong>> Hashes = new(Load);

    /// <summary>What the English list does not know, and what thieves in Vietnam and thieves of this software try.</summary>
    private static readonly FrozenSet<string> More =
    [
        "admin", "anhyeuem", "anyshop", "banhang", "cuahang", "danang", "emyeuanh", "haiphong", "hanoi", "khongbiet", "khongcomatkhau", "matkhau", "nhanvien",
        "saigon", "tphcm", "vietnam", "xinchao", "yeuanh", "yeuem",
    ];

    /// <summary>Also finds a common word with numbers or signs around it or in place of letters, such as "Dragon2026!" and "P@ssw0rd123".</summary>
    public static bool Contains(string password)
    {
        var text = password.ToLowerInvariant();
        var word = text.TrimStart(NotLetters).TrimEnd(NotLetters);
        return text.Distinct().Count() < 4 || new[] { text, word, Read(word), Read(text).TrimEnd(NotLetters) }.Any(t => More.Contains(t) || Hashes.Value.Contains(HashOf(t)));
    }

    /// <summary>Signs that people write for letters.</summary>
    private static string Read(string text) =>
        text.Replace('@', 'a').Replace('4', 'a').Replace('0', 'o').Replace('3', 'e').Replace('1', 'i').Replace('$', 's').Replace('5', 's');

    private static char[] NotLetters { get; } = [.. Enumerable.Range(' ', '~' - ' ' + 1).Select(c => (char)c).Where(c => !char.IsAsciiLetter(c))];

    private static ulong HashOf(string text) => BinaryPrimitives.ReadUInt64BigEndian(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    private static FrozenSet<ulong> Load()
    {
        using var file = typeof(CommonPasswords).Assembly.GetManifestResourceStream("common-passwords.bin")!;
        var bytes = new byte[file.Length];
        file.ReadExactly(bytes);
        return Enumerable.Range(0, bytes.Length / sizeof(ulong))
            .Select(i => BinaryPrimitives.ReadUInt64BigEndian(bytes.AsSpan(i * sizeof(ulong)))).ToFrozenSet();
    }
}
