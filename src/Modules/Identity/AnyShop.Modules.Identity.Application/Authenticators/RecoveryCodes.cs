using System.Security.Cryptography;
using System.Text;

namespace AnyShop.Modules.Identity.Application.Authenticators;

/// <summary>Codes on paper for a lost phone. 80 random bits each, so a fast hash is enough and nobody can guess one.</summary>
internal static class RecoveryCodes
{
    private const int Count = 10;

    public static IReadOnlyList<string> Generate() =>
        [.. Enumerable.Range(0, Count).Select(_ => string.Join('-', TimeCodes.ToText(RandomNumberGenerator.GetBytes(10)).Chunk(4).Select(c => new string(c))))];

    /// <summary>However it is typed: with small letters, spaces or without the lines in between.</summary>
    public static string Hash(string code) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Normalize(code))));

    public static string Normalize(string? code) => string.Concat((code ?? "").Where(char.IsLetterOrDigit)).ToUpperInvariant();
}
