using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace AnyShop.Modules.Identity.Application.Assistants;

/// <summary>
/// Keys are 256 random bits, so a fast hash is enough: unlike a password, a key cannot be guessed from a list.
/// </summary>
public static class AssistantKeys
{
    private const string Prefix = "anyshop_ai_";

    public static string Generate() => Prefix + Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));

    public static string Hash(string key) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
}
