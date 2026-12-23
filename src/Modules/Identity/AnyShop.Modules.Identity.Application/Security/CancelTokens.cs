using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace AnyShop.Modules.Identity.Application.Security;

/// <summary>256 random bits, so a fast hash is enough and nobody can guess one.</summary>
internal static class CancelTokens
{
    public static string Generate() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));

    public static string Hash(string token) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
