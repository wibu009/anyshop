using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Catalog.Application.ProductTypes;
using AnyShop.Modules.Configuration.Application.Drafts.GetDraft;
using AnyShop.Modules.Configuration.Application.Drafts.GetDrafts;
using AnyShop.Modules.Identity.Application.Accounts;
using AnyShop.Modules.Identity.Application.Assistants;
using AnyShop.Modules.Identity.Application.Assistants.CreateAiAssistant;
using AnyShop.Modules.Identity.Application.Auditing.GetAuditLog;
using ModelContextProtocol;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace AnyShop.IntegrationTests.Configuration;

/// <summary>The milestone 2 acceptance check, with a real MCP client, and the limits of an AI assistant.</summary>
public sealed class McpTests(Shop shop) : IClassFixture<Shop>
{
    private static readonly object Comic = new { name = "Comic", attributes = new[] { new { key = "artist", name = "Artist", kind = "Text", required = true } } };

    [Fact]
    public async Task An_assistant_drafts_the_owner_publishes_and_rolls_back()
    {
        await TurnOnAsync();
        await using var assistant = await ConnectAsync(await CreateKeyAsync("Shop helper"));

        Assert.Contains("\"book\"", Text(await assistant.CallToolAsync("describe_shop")));
        Assert.Contains("productTypes", Text(await assistant.CallToolAsync("get_configuration_schema")));
        var created = Json(await assistant.CallToolAsync("create_draft", new Dictionary<string, object?>
        {
            ["title"] = "Sell comics", ["changes"] = new[] { new { section = "productTypes", key = "comic", value = Comic } },
        }));
        var id = created["id"]!.GetValue<Guid>();
        Assert.EndsWith($"/#/configuration/drafts/{id}", created["ownerLink"]!.GetValue<string>());
        Assert.True(Json(await assistant.CallToolAsync("validate_draft", Arguments(id)))["isValid"]!.GetValue<bool>());
        Assert.Equal("Added", Json(await assistant.CallToolAsync("preview_draft", Arguments(id)))["preview"]![0]!["kind"]!.GetValue<string>());

        // The assistant has no way to publish: there is no such tool.
        Assert.Equal(["add_picture", "create_draft", "describe_shop", "edit_draft", "get_configuration_schema", "list_pictures", "look_at_draft", "preview_draft", "show_picture", "update_draft", "validate_draft"],
            (await assistant.ListToolsAsync()).Select(t => t.Name).Order());
        await Assert.ThrowsAnyAsync<McpException>(async () => await assistant.CallToolAsync("publish_draft", Arguments(id)));

        // The owner previews and approves, the assistant edits, and publishing fails.
        var draft = await shop.GetAsync<DraftResponse>($"/api/configuration/drafts/{id}");
        Assert.Equal(("AiAgent", "Shop helper", ShopFactory.OwnerEmail), (draft.CreatedBy.Type, draft.CreatedBy.Name, draft.CreatedBy.OnBehalfOf));
        Assert.Equal(HttpStatusCode.OK, (await shop.Owner.DraftActionAsync(draft, "approve")).Status);
        await assistant.CallToolAsync("update_draft", new Dictionary<string, object?>
        {
            ["id"] = id, ["revision"] = 1, ["title"] = "Sell comics and more",
            ["changes"] = new[] { new { section = "productTypes", key = "comic", value = Comic } },
        });
        Assert.Equal("draft_edited", (await shop.Owner.DraftActionAsync(draft, "publish")).ErrorCode);
        Assert.Equal("not_approved", (await shop.Owner.DraftActionAsync(draft, "publish", revision: 2)).ErrorCode);

        // The owner approves the new revision, publishes it, and rolls it back.
        await shop.Owner.DraftActionAsync(draft, "approve", revision: 2);
        var published = (await shop.Owner.DraftActionAsync(draft, "publish", revision: 2)).Read<DraftResponse>();
        Assert.False((await FindTypeAsync("comic")).IsArchived);
        var version = published.PublishedVersion!.Value;
        Assert.Equal(HttpStatusCode.Created, (await shop.Owner.RollBackAsync(version - 1, version)).Status);
        Assert.True((await FindTypeAsync("comic")).IsArchived);

        var log = await shop.GetAsync<List<AuditEntryResponse>>("/api/audit-log");
        Assert.Equal("AiAgent", log.First(e => e.Action == "draft.created" && e.SubjectId == id.ToString()).Actor.Type);
        Assert.Equal("Human", log.First(e => e.Action == "configuration.published").Actor.Type);
    }

    [Fact]
    public async Task A_mistake_reaches_the_assistant_as_a_message_it_can_act_on()
    {
        await TurnOnAsync();
        await using var assistant = await ConnectAsync(await CreateKeyAsync("Clumsy helper"));

        var result = await assistant.CallToolAsync("create_draft", new Dictionary<string, object?>
        {
            ["title"] = "Oops", ["changes"] = new[] { new { section = "gateways", key = "x", value = new { } } },
        });

        Assert.True(result.IsError);
        Assert.Contains("The section must be one of: books, events, features, pages, productTypes, rules, settings, theme.", Text(result));
    }

    [Fact]
    public async Task An_assistant_that_rewrites_the_owners_draft_is_named_on_it_and_cannot_flood_the_list()
    {
        await TurnOnAsync();
        await using var assistant = await ConnectAsync(await CreateKeyAsync("Busy helper"));
        var changes = new[] { new { section = "productTypes", key = "zine", value = Comic } };
        var draft = await shop.Owner.CreateDraftAsync(new Change("productTypes", "zine", Comic));

        Json(await assistant.CallToolAsync("update_draft", new Dictionary<string, object?>
        {
            ["id"] = draft.Id, ["revision"] = 1, ["title"] = "Mine now", ["changes"] = changes,
        }));
        var edited = await shop.GetAsync<DraftResponse>($"/api/configuration/drafts/{draft.Id}");
        Assert.Equal(("Human", "Busy helper"), (edited.CreatedBy.Type, edited.UpdatedBy.Name));

        var create = new Dictionary<string, object?> { ["title"] = "Again", ["changes"] = changes };
        for (var i = 0; i < 20; i++)
        {
            Json(await assistant.CallToolAsync("create_draft", create));
        }

        Assert.Contains("already have 20 open drafts", Text(await assistant.CallToolAsync("create_draft", create)));
        var nul = await assistant.CallToolAsync("create_draft", new Dictionary<string, object?> { ["title"] = "a\0b", ["changes"] = changes });
        Assert.Contains("NUL character", Text(nul));
    }

    [Fact]
    public async Task A_cookie_and_a_key_together_act_as_the_assistant_and_never_as_the_owner()
    {
        await TurnOnAsync();
        var both = await shop.Factory.SignInAsync();
        var key = new AuthenticationHeaderValue("Bearer", await CreateKeyAsync("Confused helper"));
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/mcp");
        request.Headers.Authorization = key;
        request.Headers.Accept.ParseAdd("application/json, text/event-stream");
        request.Content = JsonContent.Create(new
        {
            jsonrpc = "2.0", id = 1, method = "tools/call",
            @params = new { name = "create_draft", arguments = new { title = "Who am I", changes = Array.Empty<object>() } },
        });

        Assert.Equal(HttpStatusCode.OK, (await both.SendAsync(request)).StatusCode);

        var draft = (await shop.GetAsync<List<DraftSummaryResponse>>("/api/configuration/drafts?isOpen=true")).Single(d => d.Title == "Who am I");
        Assert.Equal(("AiAgent", "Confused helper"), (draft.CreatedBy.Type, draft.CreatedBy.Name));
    }

    [Fact]
    public async Task The_key_opens_only_the_mcp_server_and_the_browser_session_does_not_open_it()
    {
        await TurnOnAsync();
        var draft = await shop.Owner.CreateDraftAsync(new Change("productTypes", "zine", new { name = "Zine", attributes = Array.Empty<object>() }));
        await shop.Owner.DraftActionAsync(draft, "approve");
        var thief = shop.Factory.CreateBrowser();
        thief.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await CreateKeyAsync("Stolen helper"));

        foreach (var action in new[] { "approve", "publish", "discard" })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await thief.DraftActionAsync(draft, action)).Status);
        }

        Assert.Equal(HttpStatusCode.Unauthorized, (await thief.RollBackAsync(1, 2)).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await thief.GetAsync("/api/orders")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await thief.SendAsync(HttpMethod.Post, "/api/ai-assistants", new { name = "Me", daysValid = 1 })).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, await PingAsync(shop.Owner));
        Assert.Equal(HttpStatusCode.OK, await PingAsync(thief));
    }

    [Fact]
    public async Task A_revoked_expired_or_wrong_key_and_a_turned_off_feature_stop_the_assistant_at_once()
    {
        await TurnOnAsync();
        var client = shop.Factory.CreateBrowser();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await CreateKeyAsync("Short-lived helper"));
        Assert.Equal(HttpStatusCode.OK, await PingAsync(client));

        await shop.Owner.PublishAsync(new Change("features", "ai-assistant", new { enabled = false }));
        Assert.Equal(HttpStatusCode.Forbidden, await PingAsync(client));
        await TurnOnAsync();
        Assert.Equal(HttpStatusCode.OK, await PingAsync(client));

        await shop.Database.ExecuteAsync("UPDATE ai_assistants SET expires_at = now() - interval '1 second' WHERE name = 'Short-lived helper'");
        Assert.Equal(HttpStatusCode.Unauthorized, await PingAsync(client));
        await shop.Database.ExecuteAsync("UPDATE ai_assistants SET expires_at = now() + interval '1 day' WHERE name = 'Short-lived helper'");
        Assert.Equal(HttpStatusCode.OK, await PingAsync(client));

        var id = (await shop.GetAsync<List<AiAssistantResponse>>("/api/ai-assistants")).Single(a => a.Name == "Short-lived helper").Id;
        Assert.Equal(HttpStatusCode.OK, (await shop.Owner.SendAsync(HttpMethod.Post, $"/api/ai-assistants/{id}/revoke")).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, await PingAsync(client));

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "anyshop_ai_wrong");
        Assert.Equal(HttpStatusCode.Unauthorized, await PingAsync(client));
    }

    [Fact]
    public async Task The_key_is_shown_once_and_stored_only_as_a_hash()
    {
        var key = await CreateKeyAsync("Secret helper");

        Assert.DoesNotContain(key, (await shop.Owner.SendAsync(HttpMethod.Get, "/api/ai-assistants")).Body);
        Assert.DoesNotContain(key, (await shop.Owner.SendAsync(HttpMethod.Get, "/api/audit-log")).Body);
        Assert.Equal(1, await shop.CountAsync("ai_assistants", $"key_hash = '{AssistantKeys.Hash(key)}'"));
        Assert.Equal(0, await shop.CountAsync("ai_assistants", $"ai_assistants::text LIKE '%{key}%'"));
    }

    [Fact]
    public async Task The_ai_agent_account_can_draft_but_cannot_decide()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var factory = new ShopFactory(database.ConnectionString)
        {
            EnvironmentName = "Development", Settings = new() { [AiAgentAccounts.Setting] = "true" },
        };
        var owner = await factory.SignInAsync();
        var agent = await factory.SignInAsync(AiAgentAccounts.OwnerEmail, AiAgentAccounts.OwnerPassword);
        var draft = await agent.CreateDraftAsync(new Change("productTypes", "ai-zine", new { name = "AI - Zine", attributes = Array.Empty<object>() }));

        Assert.Equal(HttpStatusCode.Forbidden, (await agent.DraftActionAsync(draft, "approve")).Status);
        await owner.DraftActionAsync(draft, "approve");
        Assert.Equal(HttpStatusCode.Forbidden, (await agent.DraftActionAsync(draft, "publish")).Status);
        await owner.DraftActionAsync(draft, "publish");
        Assert.Equal(HttpStatusCode.Forbidden, (await agent.RollBackAsync(1, 2)).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await agent.SendAsync(HttpMethod.Post, "/api/ai-assistants", new { name = "Friend", daysValid = 1 })).Status);
    }

    /// <summary>The milestone 12 acceptance check for an assistant that a person talks to.</summary>
    [Fact]
    public async Task An_assistant_changes_small_parts_and_sees_what_it_designs()
    {
        await TurnOnAsync();
        await using var assistant = await ConnectAsync(await CreateKeyAsync("Designer"));
        Task<CallToolResult> CallAsync(string tool, object arguments) =>
            assistant.CallToolAsync(tool, JsonSerializer.SerializeToNode(arguments)!.AsObject().ToDictionary(a => a.Key, a => (object?)a.Value)).AsTask();
        var page = new { title = "Home", blocks = new[] { new { type = "hero", title = "Books" } } };
        var id = Json(await CallAsync("create_draft", new { title = "New look", changes = new[] { new { section = "pages", key = "home", value = page } } }))["id"]!.GetValue<Guid>();

        const string dot = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==";
        var picture = Json(await CallAsync("add_picture", new { base64 = dot, description = "A dot" }))["id"]!.GetValue<Guid>();
        Assert.Contains(picture.ToString(), Text(await CallAsync("list_pictures", new { })));
        Assert.Equal("image/png", Assert.IsType<ImageContentBlock>(Assert.Single((await CallAsync("show_picture", new { id = picture })).Content)).MimeType);

        var edited = Json(await CallAsync("edit_draft", new
        {
            id, revision = 1,
            edits = new object[] { new { section = "pages", key = "home", path = "blocks/0/title", value = "Old Books" }, new { section = "pages", key = "home", path = "blocks/0/image", value = picture } },
        }));
        Assert.Equal((2, 0), (edited["revision"]!.GetValue<int>(), edited["problems"]!.AsArray().Count));
        Assert.True((await CallAsync("edit_draft", new { id, revision = 1, edits = new[] { new { section = "pages", key = "home", path = "title", value = "x" } } })).IsError);

        var address = Json(await CallAsync("look_at_draft", new { id }))["address"]!.GetValue<string>();
        var seen = await shop.Factory.CreateBrowser().SendAsync(HttpMethod.Post, "/api/web-shop/shared-draft", new { token = address.Split("#look=")[1] });
        Assert.Contains("Old Books", seen.Body);
        Assert.Contains(picture.ToString(), seen.Body);
    }

    private async Task TurnOnAsync()
    {
        var configuration = JsonNode.Parse((await shop.Owner.SendAsync(HttpMethod.Get, "/api/configuration")).Body)!;
        if (!configuration["features"]!.AsArray().Single(f => f!["key"]!.GetValue<string>() == "ai-assistant")!["isEnabled"]!.GetValue<bool>())
        {
            await shop.Owner.PublishAsync(new Change("features", "ai-assistant", new { enabled = true }));
        }
    }

    private async Task<string> CreateKeyAsync(string name)
    {
        await shop.Owner.ConfirmAsync();
        var reply = await shop.PostAsync("/api/ai-assistants", new { name, daysValid = 30 });
        Assert.True(reply.Status == HttpStatusCode.Created, reply.Body);
        return reply.Read<NewAiAssistantResponse>().Key;
    }

    private async Task<McpClient> ConnectAsync(string key) =>
        await McpClient.CreateAsync(new HttpClientTransport(new HttpClientTransportOptions
        {
            Endpoint = new Uri("https://localhost/api/mcp"),
            TransportMode = HttpTransportMode.StreamableHttp,
            AdditionalHeaders = new Dictionary<string, string> { ["Authorization"] = $"Bearer {key}" },
        }, shop.Factory.CreateBrowser()));

    private static async Task<HttpStatusCode> PingAsync(HttpClient client)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/mcp");
        request.Content = JsonContent.Create(new { jsonrpc = "2.0", id = 1, method = "tools/list" });
        request.Headers.Accept.ParseAdd("application/json, text/event-stream");
        using var response = await client.SendAsync(request);
        return response.StatusCode;
    }

    private async Task<ProductTypeResponse> FindTypeAsync(string key) =>
        (await shop.GetAsync<List<ProductTypeResponse>>("/api/product-types")).Single(t => t.Key == key);

    private static Dictionary<string, object?> Arguments(Guid id) => new() { ["id"] = id };

    private static string Text(CallToolResult result) => result.Content.OfType<TextContentBlock>().Single().Text;

    private static JsonNode Json(CallToolResult result)
    {
        Assert.False(result.IsError ?? false, Text(result));
        return JsonNode.Parse(Text(result))!;
    }
}
