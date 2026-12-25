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

    /// <returns>Null if nobody knows what happened: no connection, too late, or an error on the side of the carrier.</returns>
    public async Task<JsonObject?> SendAsync(HttpMethod method, Uri address, IEnumerable<(string Name, string Value)> headers, JsonObject? body, CancellationToken ct)
    {
        using var response = await OpenAsync(method, address, headers, body, ct);
        if (response is null)
        {
            return null;
        }

        try
        {
            return await response.Content.ReadFromJsonAsync<JsonObject>(ct);
        }
        catch (Exception e) when (IsNoAnswer(e, ct))
        {
            LogNoAnswer(address.Host, e.GetType().Name);
            return null;
        }
    }

    /// <summary>For a label, which can be a file or an error in JSON.</summary>
    public async Task<(byte[]? Pdf, JsonObject? Answer)> DownloadAsync(Uri address, IEnumerable<(string Name, string Value)> headers, CancellationToken ct)
    {
        using var response = await OpenAsync(HttpMethod.Get, address, headers, null, ct);
        if (response is null)
        {
            return (null, null);
        }

        try
        {
            var bytes = await response.Content.ReadAsByteArrayAsync(ct);
            // What the content says counts, and not what the header claims.
            return bytes.AsSpan().StartsWith("%PDF"u8) ? (bytes, null) : (null, JsonNode.Parse(bytes) as JsonObject);
        }
        catch (Exception e) when (IsNoAnswer(e, ct))
        {
            LogNoAnswer(address.Host, e.GetType().Name);
            return (null, null);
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
            if ((int)response.StatusCode is < 500 and not 408 and not 429)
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

/// <summary>Carriers write the same value as a number, as a text, or not at all.</summary>
internal static class CarrierJson
{
    /// <summary>Vietnam has no summer time.</summary>
    private static readonly TimeSpan Vietnam = TimeSpan.FromHours(7);

    public static string? Text(this JsonNode? node, string key) => node is JsonObject o && o[key] is JsonValue value
        ? value.GetValueKind() == JsonValueKind.String ? value.GetValue<string>().Trim() is { Length: > 0 } text ? text : null : value.ToJsonString()
        : null;

    public static decimal? Number(this JsonNode? node, string key) =>
        decimal.TryParse(node.Text(key), NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : null;

    public static bool IsTrue(this JsonNode? node, string key) => node.Text(key) is "true" or "1";

    /// <summary>The day in Vietnam at a moment.</summary>
    public static DateOnly? Day(this JsonNode? node, string key) =>
        DateTimeOffset.TryParse(node.Text(key), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var time) && time.Year > 2000
            ? DateOnly.FromDateTime(time.ToOffset(Vietnam).DateTime) : null;
}
