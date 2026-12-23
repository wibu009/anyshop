using System.Security.Cryptography;
using System.Text.Json;
using AnyShop.Common.Application.Serialization;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Common.Application.Idempotency;

/// <summary>
/// The client chooses the ID of a sale, receipt or return, so it can repeat a request without creating a
/// second record. The fingerprint tells a repeated request from a different one with the same ID (rule 5.9).
/// </summary>
public static class RequestFingerprint
{
    private static readonly JsonSerializerOptions Json = new() { Converters = { new DecimalStringConverter() } };

    /// <summary>Pass the content in a fixed order, so the order of lines in the request does not matter.</summary>
    public static string Of<T>(T content) =>
        Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(content, Json)));

    /// <summary>What to answer when a record with this ID exists already.</summary>
    public static Result<SaveOutcome> Compare(string saved, string received) =>
        saved == received
            ? SaveOutcome.AlreadySaved
            : Error.Conflict("request_id_reused",
                "This ID was already used for a request with different content. Nothing new was saved.");

    public static void CheckId(InputChecks checks, Guid id) =>
        checks.That(id != Guid.Empty, "id", "The request needs its own ID.");
}
