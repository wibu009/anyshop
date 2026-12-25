using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using AnyShop.Modules.Identity.Application.Auditing;
using Microsoft.Extensions.Logging;

namespace AnyShop.Modules.Identity.Infrastructure.Auditing;

internal sealed partial class HttpAuditStorage(HttpClient http, AuditCopySettings settings, ILogger<HttpAuditStorage> logger) : IAuditStorage
{
    public string? Host => settings.SendTo?.Host;

    public string AddressHash { get; } = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(settings.SendTo?.ToString() ?? "")));

    public async Task<bool> SendAsync(string lines, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, settings.SendTo)
        {
            Content = new StringContent(lines, Encoding.UTF8, "application/x-ndjson"),
        };
        request.Headers.Add("X-Shop", settings.Shop);
        if (!string.IsNullOrEmpty(settings.Key))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.Key);
        }

        try
        {
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            if (!response.IsSuccessStatusCode)
            {
                LogRefused(settings.SendTo!.Host, (int)response.StatusCode);
            }

            return response.IsSuccessStatusCode;
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            LogAway(settings.SendTo!.Host, e.GetType().Name);
            return false;
        }
    }

    [LoggerMessage(LogLevel.Warning, "The storage of the audit log at {Host} answered {Status}")]
    private partial void LogRefused(string host, int status);

    [LoggerMessage(LogLevel.Warning, "The storage of the audit log at {Host} did not answer: {Reason}")]
    private partial void LogAway(string host, string reason);
}
