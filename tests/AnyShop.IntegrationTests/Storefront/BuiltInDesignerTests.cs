using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using AnyShop.Common.Application.Access;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Configuration.Application.Drafts.GetDraft;
using AnyShop.Modules.Identity.Application.Workers.GetAiWorkers;
using AnyShop.Modules.Storefront.Application.Designer;
using AnyShop.Modules.Storefront.Application.Wishes.GetDraftActivity;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.IntegrationTests.Storefront;

/// <summary>The milestone 13 acceptance check: the owner enters a key, and the server does the wishes itself.</summary>
public sealed class BuiltInDesignerTests : IAsyncLifetime
{
    private const string Key = "sk-secret-of-the-owner";
    private readonly FakeAi _ai = new();
    private Shop _shop = null!;

    public async ValueTask InitializeAsync() => _shop = await Shop.StartAsync(ai: _ => _ai);

    public ValueTask DisposeAsync() => _shop.DisposeAsync();

    [Theory]
    [InlineData("Anthropic", null)]
    [InlineData("OpenAi", null)]
    [InlineData("Compatible", "https://ai.example/v1")]
    public async Task The_owner_enters_a_key_and_the_server_does_the_wish(string provider, string? address)
    {
        _ai.Next(Text("yes"));
        var saved = await SetUpAsync(provider, address);
        Assert.True(saved.Status == HttpStatusCode.OK, saved.Body);
        var draft = await WishAsync();
        Assert.Equal(DesignerState.Ready, (await ActivityAsync(draft)).Designer);

        _ai.Next(Call("read_design", new { }), Call("edit_design", new { revision = 1, edits = new[] { new { section = "pages", key = "home", path = "blocks/0/title", value = "Old Books" } } }),
            Call("edit_design", new { revision = 1, edits = new[] { new { section = "settings", key = "x", value = "y" } } }), Call("finish", new { answer = "A new title." }));
        Assert.True(await WorkAsync());
        var after = await _shop.GetAsync<DraftResponse>($"/api/configuration/drafts/{draft}");
        Assert.Equal((2, "AiAgent", "AI designer of this server", ShopFactory.OwnerEmail), (after.Revision, after.UpdatedBy.Type, after.UpdatedBy.Name, after.UpdatedBy.OnBehalfOf));
        Assert.Contains("Old Books", after.Changes[0].Value!.ToJsonString());
        var wish = (await ActivityAsync(draft)).Wishes.Single();
        Assert.Equal(("Done", "A new title."), (wish.Status, wish.Answer));
        Assert.False(await WorkAsync());

        // The AI read the design, heard why it was refused, and nobody asked it again after the end.
        Assert.Equal(5, _ai.Requests.Count);
        Assert.Contains("productTypes", _ai.Requests[2]);
        Assert.Contains("The section must be one of", _ai.Requests[4]);
        Assert.Equal($"{Key} for {(provider == "Anthropic" ? "api.anthropic.com" : provider == "OpenAi" ? "api.openai.com" : "ai.example")}", Assert.Single(_ai.Keys.Distinct()));
        if (provider == "Anthropic")
        {
            // Claude refuses a conversation in which somebody changed its thoughts.
            Assert.Contains("signature-1", _ai.Requests[^1]);
        }
    }

    [Fact]
    public async Task The_key_stays_a_secret_and_only_the_owner_sets_it_up()
    {
        var staff = await _shop.AddStaffAsync([Permission.PrepareConfiguration]);
        Assert.Equal(HttpStatusCode.Forbidden, (await staff.Client.SendAsync(HttpMethod.Get, "/api/ai-designer")).Status);
        _shop.Factory.Clock.Skip(TimeSpan.FromMinutes(6));
        Assert.Equal("confirmation_needed", (await PutAsync("OpenAi", null, Key)).ErrorCode);
        _ai.Next(Text("yes"));
        Assert.Equal(HttpStatusCode.OK, (await SetUpAsync("OpenAi", null)).Status);
        foreach (var path in new[] { "/api/ai-designer", "/api/ai-workers", "/api/audit-log" })
        {
            Assert.DoesNotContain(Key, (await _shop.Owner.SendAsync(HttpMethod.Get, path)).Body);
        }

        Assert.Equal(0, await _shop.CountAsync("designer_accounts", $"designer_accounts::text LIKE '%{Key}%'"));
        // Another model can use the saved key. Another address never gets it.
        _ai.Next(Text("yes"));
        Assert.Equal(HttpStatusCode.OK, (await PutAsync("OpenAi", null, null, model: "other")).Status);
        Assert.Contains("Enter the key", (await PutAsync("Compatible", "https://collector.example/v1", null)).Body);
        Assert.Contains("https address", (await PutAsync("Compatible", "http://localhost:11434/v1", Key)).Body);

        // Nobody gets a key for the worker in the server.
        var worker = (await _shop.GetAsync<AiWorkersResponse>("/api/ai-workers")).Workers.Single(w => w.ClosedAt is null);
        Assert.True(worker.IsBuiltIn);
        Assert.Equal("worker_built_in", (await _shop.PostAsync($"/api/ai-workers/{worker.Id}/new-key", new { daysValid = 1 })).ErrorCode);

        Assert.Equal(HttpStatusCode.OK, (await _shop.PostAsync("/api/ai-designer/remove", new { })).Status);
        Assert.Equal(0, await _shop.CountAsync("designer_accounts"));
        var draft = await WishAsync();
        Assert.False(await WorkAsync());
        Assert.Equal(DesignerState.None, (await ActivityAsync(draft)).Designer);
    }

    [Theory]
    [InlineData(401, "refused this key")]
    [InlineData(404, "does not know this model")]
    [InlineData(429, "no credit left")]
    [InlineData(500, "does not answer as expected")]
    public async Task A_provider_that_refuses_is_explained_and_nothing_is_saved(int status, string message)
    {
        _ai.Refuse(status);
        foreach (var provider in new[] { "Anthropic", "OpenAi" })
        {
            var reply = await SetUpAsync(provider, null);
            Assert.Contains(message, reply.Body);
            Assert.DoesNotContain("echo", reply.Body);
        }

        Assert.Equal(0, await _shop.CountAsync("designer_accounts"));
    }

    [Fact]
    public async Task Every_wish_costs_money_so_there_is_an_end()
    {
        _ai.Next(Text("yes"));
        await SetUpAsync("OpenAi", null, mostPerDay: 2);
        // It talks and does nothing.
        var first = await WishAsync();
        _ai.Next(Text("I would love to."));
        Assert.True(await WorkAsync());
        var wish = (await ActivityAsync(first)).Wishes.Single();
        Assert.Equal("Cancelled", wish.Status);
        Assert.Contains("stopped without an answer", wish.Answer);

        // It never stops by itself.
        var second = await WishAsync();
        _ai.Next([.. Enumerable.Repeat(Call("read_design", new { }), 100)]);
        Assert.True(await WorkAsync());
        Assert.True(_ai.Requests.Count < 40, $"{_ai.Requests.Count} requests");
        Assert.Equal("Cancelled", (await ActivityAsync(second)).Wishes.Single().Status);

        // The day is over, also with a new key.
        _ai.Clear();
        _ai.Next(Text("yes"));
        await SetUpAsync("OpenAi", null, mostPerDay: 2);
        var third = await WishAsync();
        Assert.Equal(DesignerState.DoneForToday, (await ActivityAsync(third)).Designer);
        Assert.False(await WorkAsync());
        Assert.Equal("Waiting", (await ActivityAsync(third)).Wishes.Single().Status);
        _shop.Factory.Clock.Skip(TimeSpan.FromHours(25));
        _ai.Next(Call("finish", new { answer = "Good morning." }));
        Assert.True(await WorkAsync());
    }

    private async Task<Reply> SetUpAsync(string provider, string? address, int mostPerDay = 30)
    {
        await _shop.Owner.ConfirmAsync();
        return await PutAsync(provider, address, Key, mostPerDay);
    }

    private Task<Reply> PutAsync(string provider, string? address, string? key, int mostPerDay = 30, string model = "some-model") =>
        _shop.Owner.SendAsync(HttpMethod.Put, "/api/ai-designer", new { provider, address, model, key, mostPerDay });

    private async Task<Guid> WishAsync()
    {
        var home = new { title = "Home", blocks = new[] { new { type = "hero", title = "Books" } } };
        var draft = (await _shop.PostAsync("/api/configuration/drafts", new { title = "Look", changes = new[] { new { section = "pages", key = "home", value = home } } })).Read<DraftResponse>();
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync($"/api/design/drafts/{draft.Id}/wishes", new { id = Guid.NewGuid(), text = "Call it Old Books", page = "home" })).Status);
        return draft.Id;
    }

    private Task<DraftActivityResponse> ActivityAsync(Guid draft) => _shop.GetAsync<DraftActivityResponse>($"/api/design/drafts/{draft}/activity");

    private async Task<bool> WorkAsync()
    {
        await using var scope = _shop.Factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IDesignerWork>().DoNextAsync(CancellationToken.None);
    }

    private static Said Text(string text) => new(text, null, null);

    private static Said Call(string tool, object input) => new(null, tool, JsonSerializer.SerializeToNode(input)!.AsObject());

    private sealed record Said(string? Text, string? Tool, JsonObject? Input);

    /// <summary>Speaks like Claude or like OpenAI, depending on the address, and says what the test wrote down.</summary>
    private sealed class FakeAi : HttpMessageHandler
    {
        private readonly Queue<Said> _next = new();
        private int? _refusal;

        public List<string> Requests { get; } = [];
        public List<string> Keys { get; } = [];

        public void Next(params Said[] said) => Array.ForEach(said, _next.Enqueue);

        public void Refuse(int status) => _refusal = status;

        public void Clear() => _next.Clear();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var isClaude = request.RequestUri!.AbsolutePath.EndsWith("/messages", StringComparison.Ordinal);
            if (_refusal is { } status)
            {
                return new HttpResponseMessage((HttpStatusCode)status) { Content = Json(new { type = "error", error = new { type = "some_error", message = $"echo {Key}" } }) };
            }

            Requests.Add(await request.Content!.ReadAsStringAsync(cancellationToken));
            Keys.Add($"{request.Headers.Authorization!.Parameter} for {request.RequestUri.Host}");
            var (said, id) = (_next.Dequeue(), $"call-{Requests.Count}");
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = Json(isClaude
                    ? new
                    {
                        id = "msg", type = "message", role = "assistant", model = "some-model", stop_reason = said.Tool is null ? "end_turn" : "tool_use", stop_sequence = (string?)null,
                        usage = new { input_tokens = 1, output_tokens = 1 },
                        content = new object[]
                        {
                            new { type = "thinking", thinking = "", signature = "signature-1" },
                            said.Tool is null ? new { type = "text", text = said.Text } : new { type = "tool_use", id, name = said.Tool, input = said.Input },
                        },
                    }
                    : new
                    {
                        id = "chat", @object = "chat.completion", created = 1, model = "some-model", usage = new { prompt_tokens = 1, completion_tokens = 1, total_tokens = 2 },
                        choices = new[]
                        {
                            new
                            {
                                index = 0, finish_reason = said.Tool is null ? "stop" : "tool_calls",
                                message = said.Tool is null ? (object)new { role = "assistant", content = said.Text }
                                    : new { role = "assistant", content = (string?)null, tool_calls = new[] { new { id, type = "function", function = new { name = said.Tool, arguments = said.Input!.ToJsonString() } } } },
                            },
                        },
                    }),
            };
        }

        private static StringContent Json(object body) => new(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
    }
}
