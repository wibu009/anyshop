using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;

namespace AnyShop.Modules.Orders.Infrastructure.Online.Carriers;

/// <summary>Sends requests to carriers and reads their answers, which are not always as strict as their documentation.</summary>
internal sealed partial class CarrierHttp(HttpClient http, ILogger<CarrierHttp> logger)
{
    private static readonly JsonSerializerOptions Json = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>What a carrier answers is short. A label is the longest.</summary>
    public const int MostBytes = 5_000_000;

    public async Task<CarrierReply> SendAsync(HttpMethod method, Uri address, IEnumerable<(string Name, string Value)> headers, JsonObject? body, CancellationToken ct)
    {
        using var response = await OpenAsync(method, address, headers, body, ct);
        if (response is null)
        {
            return CarrierReply.None;
        }

        var status = (int)response.StatusCode;
        try
        {
            return new CarrierReply(status, await response.Content.ReadFromJsonAsync<JsonObject>(ct));
        }
        catch (Exception e) when (IsNoAnswer(e, ct))
        {
            LogNoAnswer(address.Host, e.GetType().Name);
            return new CarrierReply(status, null);
        }
    }

    /// <summary>For a label, which can be a file or an error in JSON.</summary>
    public async Task<(byte[]? Pdf, CarrierReply Answer)> DownloadAsync(Uri address, IEnumerable<(string Name, string Value)> headers, CancellationToken ct)
    {
        using var response = await OpenAsync(HttpMethod.Get, address, headers, null, ct);
        if (response is null)
        {
            return (null, CarrierReply.None);
        }

        var status = (int)response.StatusCode;
        try
        {
            var bytes = await response.Content.ReadAsByteArrayAsync(ct);
            // What the content says counts, and not what the header claims.
            return bytes.AsSpan().StartsWith("%PDF"u8) ? (bytes, CarrierReply.None) : (null, new CarrierReply(status, JsonNode.Parse(bytes) as JsonObject));
        }
        catch (Exception e) when (IsNoAnswer(e, ct))
        {
            LogNoAnswer(address.Host, e.GetType().Name);
            return (null, new CarrierReply(status, null));
        }
    }

    private async Task<HttpResponseMessage?> OpenAsync(HttpMethod method, Uri address, IEnumerable<(string Name, string Value)> headers, JsonObject? body, CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(method, address);
            foreach (var (name, value) in headers)
            {
                request.Headers.Add(name, value);
            }

            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            request.Content = body is null ? null : JsonContent.Create(body, options: Json);
            var response = await http.SendAsync(request, ct);
            // 404 and 405 mean that the address of the carrier changed, and not that it refuses something.
            if ((int)response.StatusCode is < 500 and not (404 or 405 or 408 or 429))
            {
                return response;
            }

            LogStatus(address.Host, (int)response.StatusCode);
            response.Dispose();
        }
        catch (Exception e) when (IsNoAnswer(e, ct))
        {
            LogNoAnswer(address.Host, e.GetType().Name);
        }

        return null;
    }

    private static bool IsNoAnswer(Exception e, CancellationToken ct) =>
        e is HttpRequestException or JsonException or NotSupportedException or IOException or OperationCanceledException;

    [LoggerMessage(LogLevel.Warning, "The carrier at {Host} answered with the status {Status}")]
    private partial void LogStatus(string host, int status);

    [LoggerMessage(LogLevel.Warning, "The carrier at {Host} did not answer: {Reason}")]
    private partial void LogNoAnswer(string host, string reason);
}

/// <param name="Status">Of HTTP. 0 without any answer.</param>
/// <param name="Body">Null if nobody knows what happened: no connection, too late, an error on the side of the carrier, or no JSON.</param>
internal sealed record CarrierReply(int Status, JsonObject? Body)
{
    public static CarrierReply None { get; } = new(0, null);

    /// <summary>The carrier does not accept the key, or not from this server.</summary>
    public bool IsLockedOut => Status is 401 or 403;
}

/// <summary>Carriers write the same value as a number, as a text, or not at all.</summary>
internal static class CarrierJson
{
    /// <summary>Vietnam has no summer time.</summary>
    private static readonly TimeSpan Vietnam = TimeSpan.FromHours(7);

    /// <summary>Without the one letter that a database cannot keep.</summary>
    public static string? Text(this JsonNode? node, string key) => node is JsonObject o && o[key] is JsonValue value
        ? value.GetValueKind() == JsonValueKind.String ? value.GetValue<string>().Replace("\0", "").Trim() is { Length: > 0 } text ? text : null : value.ToJsonString()
        : null;

    public static decimal? Number(this JsonNode? node, string key) =>
        decimal.TryParse(node.Text(key), NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : null;

    public static bool IsTrue(this JsonNode? node, string key) => node.Text(key) is "true" or "1";

    /// <summary>The day in Vietnam at a moment.</summary>
    public static DateOnly? Day(this JsonNode? node, string key) =>
        DateTimeOffset.TryParse(node.Text(key), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var time) && time.Year > 2000
            ? DateOnly.FromDateTime(time.ToOffset(Vietnam).DateTime) : null;
}
