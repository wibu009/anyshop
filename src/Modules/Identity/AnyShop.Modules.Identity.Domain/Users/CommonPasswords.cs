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

    /// <summary>Also finds a common word with numbers or signs around it, such as "Dragon2026!".</summary>
    public static bool Contains(string password)
    {
        var text = password.ToLowerInvariant();
        var word = text.TrimStart(NotLetters).TrimEnd(NotLetters);
        return Hashes.Value.Contains(HashOf(text)) || Hashes.Value.Contains(HashOf(word)) || text.Distinct().Count() < 4;
    }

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
