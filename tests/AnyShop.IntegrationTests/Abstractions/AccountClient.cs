using System.Net;
using System.Text.Json.Nodes;
using AnyShop.Modules.Identity.Application.Security.GetSecurity;

namespace AnyShop.IntegrationTests.Abstractions;

/// <summary>What people do with their own account.</summary>
public static class AccountClient
{
    public static Task<Reply> SignInAsync(this HttpClient client, string email, string password) =>
        client.SendAsync(HttpMethod.Post, "/api/auth/sign-in", new { email, password });

    public static async Task<Reply> SignInAsync(this HttpClient client, SoftwareAuthenticator device)
    {
        var (id, options) = await StartAsync(client, "/api/auth/sign-in/passkey/start");
        return await client.SendAsync(HttpMethod.Post, "/api/auth/sign-in/passkey/finish", new { challengeId = id, credential = device.Get(options) });
    }

    public static Task<Reply> ConfirmAsync(this HttpClient client, string password = ShopFactory.OwnerPassword) =>
        client.SendAsync(HttpMethod.Post, "/api/auth/confirm", new { password });

    public static async Task<Reply> ConfirmAsync(this HttpClient client, SoftwareAuthenticator device)
    {
        var (id, options) = await StartAsync(client, "/api/auth/confirm/start");
        return await client.SendAsync(HttpMethod.Post, "/api/auth/confirm", new { challengeId = id, credential = device.Get(options) });
    }

    /// <summary>The session must be confirmed.</summary>
    public static async Task<Reply> AddPasskeyAsync(this HttpClient client, SoftwareAuthenticator device, string name = "My phone")
    {
        var (id, options) = await StartAsync(client, "/api/auth/passkeys/start");
        return await client.SendAsync(HttpMethod.Post, "/api/auth/passkeys", new { challengeId = id, credential = device.Create(options), name });
    }

    public static async Task<(Guid Id, JsonNode Options)> StartAsync(this HttpClient client, string path)
    {
        var reply = await client.SendAsync(HttpMethod.Post, path);
        Assert.True(reply.Status == HttpStatusCode.OK, reply.Body);
        var challenge = JsonNode.Parse(reply.Body)!;
        return (challenge["challengeId"]!.GetValue<Guid>(), challenge["options"]!);
    }

    public static Task<Reply> SetRefundLimitAsync(this HttpClient client, decimal? limit) =>
        client.SendAsync(HttpMethod.Put, "/api/security/daily-refund-limit", new { limit });

    public static async Task<SecurityResponse> GetSecurityAsync(this HttpClient client) =>
        (await client.SendAsync(HttpMethod.Get, "/api/security")).Read<SecurityResponse>();
}
