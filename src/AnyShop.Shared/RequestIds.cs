using System.Security.Cryptography;
using System.Text.Json;

namespace AnyShop.Shared;

/// <summary>
/// The client chooses the ID of a sale, receipt or return, so it can repeat a request without creating a
/// second record. The fingerprint tells a repeated request from a different one with the same ID (rule 5.9).
/// </summary>
public static class RequestIds
{
    private static readonly JsonSerializerOptions Json = new() { Converters = { new DecimalStringConverter() } };

    public static void Check(InputChecks checks, Guid id) =>
        checks.That(id != Guid.Empty, "id", "The request needs its own ID.");

    /// <summary>Pass the content in a fixed order, so the order of lines in the request does not matter.</summary>
    public static string Fingerprint<T>(T content) =>
        Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(content, Json)));

    public static void CheckSameContent(string savedFingerprint, string fingerprint)
    {
        if (savedFingerprint != fingerprint)
        {
            throw new RuleException("request_id_reused",
                "This ID was already used for a request with different content. Nothing new was saved.");
        }
    }
}
