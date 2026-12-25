using System.Security.Cryptography;
using System.Text;

namespace AnyShop.Modules.Orders.Application.Online;

/// <summary>
/// The secret in the link that a guest follows an order with (rule 10.1). The browser of the customer makes it, so
/// sending the same order again leads to the same link, and the server only keeps a hash. For the first email, it also waits encrypted until that has left.
/// </summary>
internal static class TrackingToken
{
    /// <summary>32 random bytes in base64url.</summary>
    private const int Length = 43;

    public static bool IsValid(string? token) =>
        token is { Length: Length } && token.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_') && token.Distinct().Count() > 10;

    public static string Hash(string token) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
