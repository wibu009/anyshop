using System.Net;
using System.Net.Http.Json;
using AnyShop.Modules.Configuration.Application.Drafts.GetDraft;

namespace AnyShop.IntegrationTests.Abstractions;

/// <param name="Value">Null removes the item.</param>
public sealed record Change(string Section, string Key, object? Value);

public static class ConfigurationClient
{
    private const string Drafts = "/api/configuration/drafts";

    public static async Task<Reply> SendAsync(this HttpClient client, HttpMethod method, string path, object? body = null)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Content = body is null ? null : JsonContent.Create(body, options: ShopFactory.Json);
        using var response = await client.SendAsync(request);
        return new Reply(response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    public static async Task<DraftResponse> CreateDraftAsync(this HttpClient client, params Change[] changes)
    {
        var reply = await client.SendAsync(HttpMethod.Post, Drafts, new { title = "A change", changes });
        Assert.True(reply.Status == HttpStatusCode.Created, reply.Body);
        return reply.Read<DraftResponse>();
    }

    public static Task<Reply> EditDraftAsync(this HttpClient client, DraftResponse draft, params Change[] changes) =>
        client.SendAsync(HttpMethod.Put, $"{Drafts}/{draft.Id}", new { draft.Revision, title = "An edited change", changes });

    /// <param name="action">approve, publish, discard or move-to-current.</param>
    public static Task<Reply> DraftActionAsync(this HttpClient client, DraftResponse draft, string action, int? revision = null) =>
        client.SendAsync(HttpMethod.Post, $"{Drafts}/{draft.Id}/{action}", new { revision = revision ?? draft.Revision });

    public static async Task<DraftResponse> PublishAsync(this HttpClient client, params Change[] changes)
    {
        var draft = await client.CreateDraftAsync(changes);
        foreach (var action in new[] { "approve", "publish" })
        {
            var reply = await client.DraftActionAsync(draft, action);
            Assert.True(reply.Status == HttpStatusCode.OK, reply.Body);
        }

        return (await client.GetFromJsonAsync<DraftResponse>($"{Drafts}/{draft.Id}", ShopFactory.Json))!;
    }

    public static async Task<Reply> RollBackAsync(this HttpClient client, int toVersion, int currentVersion) =>
        await client.SendAsync(HttpMethod.Post, $"/api/configuration/versions/{toVersion}/roll-back", new { currentVersion });
}
