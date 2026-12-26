using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;

namespace AnyShop.Modules.Orders.Infrastructure.Marketplaces;

/// <summary>
/// The server calls only these addresses. They come from the configuration of the server, never from a person who is signed in
/// (docs/SECURITY.md).
/// </summary>
public sealed record MarketplaceOptions
{
    public Uri ShopeeSandbox { get; init; } = new("https://openplatform.sandbox.test-stable.shopee.sg/");
    public Uri ShopeeLive { get; init; } = new("https://partner.shopeemobile.com/");

    /// <summary>TikTok has test shops, but no other server for them.</summary>
    public Uri TikTok { get; init; } = new("https://open-api.tiktokglobalshop.com/");
    public Uri TikTokTokens { get; init; } = new("https://auth.tiktok-shops.com/");
    public Uri TikTokConsent { get; init; } = new("https://services.tiktokshop.com/");

    /// <summary>Plays both. Only set in Development.</summary>
    public Uri? Simulator { get; init; }

    internal Uri Practice => Simulator ?? throw new InvalidOperationException("The practice system needs Development and Marketplaces:Simulator.");
}

/// <summary>Sends requests to marketplaces. Their addresses contain tokens, so nobody writes them into a log.</summary>
internal sealed partial class MarketHttp(HttpClient http, ILogger<MarketHttp> logger)
{
    public const int MostBytes = 20_000_000;

    /// <returns>Null if nobody knows what happened: no connection, too late, an error on the other side, or no JSON.</returns>
    public async Task<(int Status, JsonObject Body)?> SendAsync(HttpMethod method, Uri address, string? body, CancellationToken ct, string? token = null)
    {
        try
        {
            using var request = new HttpRequestMessage(method, address);
            if (token is not null)
            {
                request.Headers.Add("x-tts-access-token", token);
            }

            // TikTok wants this header on every request. The signature counts the letters of the body, so it goes out as it is.
            request.Content = new StringContent(body ?? "", Encoding.UTF8, "application/json");
            using var response = await http.SendAsync(request, ct);
            var status = (int)response.StatusCode;
            if (status < 500 && response.StatusCode is not (HttpStatusCode.TooManyRequests or HttpStatusCode.RequestTimeout) && JsonNode.Parse(await response.Content.ReadAsStringAsync(ct)) is JsonObject answer)
            {
                return (status, answer);
            }

            LogStatus(address.Host, status);
        }
        catch (Exception e) when (e is HttpRequestException or JsonException or IOException or OperationCanceledException && !ct.IsCancellationRequested)
        {
            LogNoAnswer(address.Host, e.GetType().Name);
        }

        return null;
    }

    [LoggerMessage(LogLevel.Warning, "The marketplace at {Host} answered with the status {Status}")]
    private partial void LogStatus(string host, int status);

    [LoggerMessage(LogLevel.Warning, "The marketplace at {Host} did not answer: {Reason}")]
    private partial void LogNoAnswer(string host, string reason);
}
