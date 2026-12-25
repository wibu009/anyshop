using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using AnyShop.Modules.Accounting.Application.Invoices;
using Microsoft.Extensions.Logging;

namespace AnyShop.Modules.Accounting.Infrastructure.Invoices;

/// <summary>Signs in at SInvoice, sends requests and reads the answers.</summary>
internal sealed partial class ViettelHttp(HttpClient http, InvoiceOptions options, ViettelTokens tokens, TimeProvider clock, ILogger<ViettelHttp> logger)
{
    /// <summary>A PDF file is the longest answer.</summary>
    public const int MostBytes = 10_000_000;
    private const string Services = "services/einvoiceapplication/api/InvoiceAPI/";
    private static readonly JsonSerializerOptions Json = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public Task<ViettelReply> PostAsync(ProviderAccount account, string path, JsonObject body, CancellationToken ct) => CallAsync(account, path, () => JsonContent.Create(body, options: Json), ct);

    public Task<ViettelReply> PostFormAsync(ProviderAccount account, string path, IReadOnlyDictionary<string, string> fields, CancellationToken ct) =>
        CallAsync(account, path, () => new FormUrlEncodedContent(fields), ct);

    private async Task<ViettelReply> CallAsync(ProviderAccount account, string path, Func<HttpContent> content, CancellationToken ct)
    {
        var host = account.Environment == ProviderEnvironment.Practice ? options.Practice : options.Viettel;
        // The password is a part of the key, so nobody gets in with a wrong one because somebody else had the right one.
        var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{host}\n{account.UserName}\n{account.Password}")));
        var isFresh = false;
        if (tokens.Known.GetValueOrDefault(key) is not { } token || token.Until <= clock.GetUtcNow())
        {
            var signedIn = await SignInAsync(host, account, ct);
            if (signedIn.Token is null)
            {
                return signedIn.Reply;
            }

            (token, isFresh) = (signedIn.Token, true);
            tokens.Known[key] = token;
        }

        var reply = await SendAsync(new Uri(host, Services + path), content(), token.Value, ct);
        if (reply.Status != 401)
        {
            return reply;
        }

        tokens.Known.TryRemove(key, out _);
        // Somebody signed the shop out over there. One more try with a new token.
        return isFresh ? reply : await CallAsync(account, path, content, ct);
    }

    private async Task<(ViettelToken? Token, ViettelReply Reply)> SignInAsync(Uri host, ProviderAccount account, CancellationToken ct)
    {
        var reply = await SendAsync(new Uri(host, "auth/login"), JsonContent.Create(new JsonObject { ["username"] = account.UserName, ["password"] = account.Password }), null, ct);
        if (reply is { Status: 200, Body: { } body } && body.Text("access_token") is { } token)
        {
            // A little earlier than it says, because a request takes time.
            var seconds = Math.Clamp(body.Number("expires_in") ?? 300, 60, 86_400) - 30;
            return (new ViettelToken(token, clock.GetUtcNow().AddSeconds((double)seconds)), reply);
        }

        // Every refusal here is about the name or the password.
        return (null, reply.Body is not null && reply.Status is >= 400 and < 500 ? reply with { Status = 401 } : reply.Status is 401 or 403 ? reply : ViettelReply.None);
    }

    private async Task<ViettelReply> SendAsync(Uri address, HttpContent content, string? token, CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, address) { Content = content };
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            if (token is not null)
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            }

            using var response = await http.SendAsync(request, ct);
            var status = (int)response.StatusCode;
            // 404 and 405 mean that the address changed, and not that the provider refuses something.
            if (status is not (404 or 405 or 408 or 429))
            {
                return new ViettelReply(status, await ReadAsync(response, ct));
            }

            LogStatus(status);
        }
        catch (Exception e) when (e is HttpRequestException or IOException or OperationCanceledException)
        {
            LogNoAnswer(e.GetType().Name);
        }

        return ViettelReply.None;
    }

    private static async Task<JsonObject?> ReadAsync(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync<JsonObject>(ct);
        }
        catch (Exception e) when (e is JsonException or NotSupportedException)
        {
            return null;
        }
    }

    [LoggerMessage(LogLevel.Warning, "SInvoice answered with the status {Status}")]
    private partial void LogStatus(int status);

    [LoggerMessage(LogLevel.Warning, "SInvoice did not answer: {Reason}")]
    private partial void LogNoAnswer(string reason);
}

internal sealed record ViettelToken(string Value, DateTimeOffset Until);

/// <summary>Only in memory. Another server signs in by itself.</summary>
internal sealed class ViettelTokens
{
    public ConcurrentDictionary<string, ViettelToken> Known { get; } = new();
}

/// <param name="Status">Of HTTP. 0 without any usable answer.</param>
internal sealed record ViettelReply(int Status, JsonObject? Body)
{
    public static ViettelReply None { get; } = new(0, null);

    public bool IsLockedOut => Status is 401 or 403;

    /// <summary>An error on their side.</summary>
    public bool IsBroken => Status >= 500;

    /// <summary>What it says about a mistake. There are several formats.</summary>
    public string? Problem => Body.Text("description") ?? Body.Text("data") ?? Body.Text("message") ?? Body.Text("error_description") ?? Body.Text("errorCode");
}

/// <summary>The same value comes as a number, as a text, or not at all.</summary>
internal static class ViettelJson
{
    public static string? Text(this JsonNode? node, string key) => node is JsonObject o && o[key] is JsonValue value
        ? value.GetValueKind() == JsonValueKind.String ? value.GetValue<string>().Trim() is { Length: > 0 } text ? text : null : value.ToJsonString()
        : null;

    public static decimal? Number(this JsonNode? node, string key) =>
        decimal.TryParse(node.Text(key), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var number) ? number : null;
}
