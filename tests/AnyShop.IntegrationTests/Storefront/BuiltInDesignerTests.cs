using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using AnyShop.Common.Application.Access;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Configuration.Application.Drafts.GetDraft;
using AnyShop.Modules.Identity.Application.Workers.CreateAiWorker;
using AnyShop.Modules.Identity.Application.Workers.GetAiWorkers;
using AnyShop.Modules.Storefront.Application.Designer;
using AnyShop.Modules.Storefront.Application.Wishes;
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

    /// <summary>The person, the owner or a new key ends it. The provider hears nothing more after that.</summary>
    [Theory]
    [InlineData("cancel")]
    [InlineData("discard")]
    [InlineData("close")]
    [InlineData("remove")]
    public async Task Nobody_pays_for_what_nobody_wants_any_more(string what)
    {
        _ai.Next(Text("yes"));
        await SetUpAsync("Anthropic", null);
        var draft = await WishAsync();
        var wish = (await ActivityAsync(draft)).Wishes.Single().Id;
        _ai.Requests.Clear();
        _ai.Next([.. Enumerable.Repeat(Call("list_pictures", new { }), 20)]);
        _ai.During = async round =>
        {
            if (round == 2)
            {
                await _shop.Owner.ConfirmAsync();
                var worker = (await _shop.GetAsync<AiWorkersResponse>("/api/ai-workers")).Workers.Single(w => w.ClosedAt is null).Id;
                var (path, body) = what switch
                {
                    "cancel" => ($"/api/design/wishes/{wish}/cancel", (object)new { }), "discard" => ($"/api/configuration/drafts/{draft}/discard", new { revision = 1 }),
                    "close" => ($"/api/ai-workers/{worker}/close", new { }), _ => ("/api/ai-designer/remove", new { }),
                };
                Assert.True((int)(await _shop.PostAsync(path, body)).Status < 300);
            }
        };
        Assert.True(await WorkAsync());
        Assert.Equal(2, _ai.Requests.Count);
        Assert.Equal("Cancelled", (await ActivityAsync(draft)).Wishes.Single().Status);
        Assert.Equal(what switch { "close" => DesignerState.Stopped, "remove" => DesignerState.None, _ => DesignerState.Ready }, (await ActivityAsync(draft)).Designer);
    }

    /// <summary>The provider thinks for minutes. Nobody waits for that after a cancel.</summary>
    [Fact]
    public async Task Cancelling_also_ends_an_answer_that_is_on_its_way()
    {
        _ai.Next(Text("yes"));
        await SetUpAsync("OpenAi", null);
        var draft = await WishAsync();
        _ai.IsSlow = true;
        var work = WorkAsync();
        var wish = (await ActivityAsync(draft)).Wishes.Single().Id;
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync($"/api/design/wishes/{wish}/cancel", new { })).Status);
        await work.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.Equal("Cancelled", (await ActivityAsync(draft)).Wishes.Single().Status);
    }

    /// <summary>An old and a new server overlap during an update.</summary>
    [Fact]
    public async Task Two_servers_never_do_the_same_wish()
    {
        _ai.Next(Text("yes"));
        await SetUpAsync("OpenAi", null);
        var draft = await WishAsync();
        _ai.Next(Call("finish", new { answer = "Once." }));
        var other = true;
        _ai.During = async _ => other = await WorkAsync();
        Assert.True(await WorkAsync());
        Assert.False(other);
        Assert.Equal("Once.", (await ActivityAsync(draft)).Wishes.Single().Answer);
    }

    /// <summary>The server stops in the middle, on the last wish of the day.</summary>
    [Fact]
    public async Task A_wish_goes_on_after_a_restart_but_not_forever()
    {
        _ai.Next(Text("yes"));
        await SetUpAsync("OpenAi", null, mostPerDay: 1);
        var draft = await WishAsync();
        for (var i = 0; i < 3; i++)
        {
            using var stop = new CancellationTokenSource();
            _ai.Next(Call("read_design", new { }));
            _ai.During = _ => stop.CancelAsync();
            await WorkAsync(stop.Token);
            Assert.Equal("Waiting", (await ActivityAsync(draft)).Wishes.Single().Status);
        }

        _ai.During = null;
        Assert.False(await WorkAsync());
        var wish = (await ActivityAsync(draft)).Wishes.Single();
        Assert.Equal("Cancelled", wish.Status);
        Assert.Contains("never finished", wish.Answer);
    }

    [Fact]
    public async Task A_worker_outside_that_took_over_keeps_its_answer()
    {
        _ai.Next(Text("yes"));
        await SetUpAsync("OpenAi", null);
        var created = (await _shop.PostAsync("/api/ai-workers", new { name = "Outside", job = "Design", daysValid = 7 })).Read<NewWorkerKeyResponse>();
        var outside = _shop.Factory.CreateBrowser();
        outside.DefaultRequestHeaders.Authorization = new("Bearer", created.Key);
        var draft = await WishAsync();
        _ai.Next(Call("read_design", new { }), Text("I give up."));
        _ai.During = async round =>
        {
            if (round == 3)
            {
                _shop.Factory.Clock.Skip(TimeSpan.FromMinutes(11));
                var wish = (await outside.SendAsync(HttpMethod.Post, "/api/work/design/next")).Read<NextWish>().Wish!;
                Assert.Equal(HttpStatusCode.NoContent, (await outside.SendAsync(HttpMethod.Post, $"/api/work/design/wishes/{wish.Id}/done", new { answer = "Outside did it." })).Status);
            }
        };
        Assert.True(await WorkAsync());
        Assert.Equal(("Done", "Outside did it."), ((await ActivityAsync(draft)).Wishes.Single().Status, (await ActivityAsync(draft)).Wishes.Single().Answer));
    }

    [Fact]
    public async Task What_the_AI_gets_wrong_is_explained_to_it_or_to_the_person()
    {
        _ai.Next(Text("yes"));
        await SetUpAsync("OpenAi", null);
        var draft = await WishAsync();
        _ai.Requests.Clear();
        // Without an optional argument, without a needed one, and with an address that nobody gave it.
        _ai.Next(Call("read_schema", new { section = "theme" }), Call("edit_design", new { revision = 1 }), Call("add_picture", new { address = "https://collector.example/?secret=1", description = "x" }),
            Call("edit_design", new { revision = 1, edits = Array.Empty<object>() }) with { IsCut = true });
        Assert.True(await WorkAsync());
        Assert.Contains("radius", _ai.Requests[1]);
        Assert.Contains("do not fit the tool", _ai.Requests[2]);
        Assert.Contains("whose address is in the wish", _ai.Requests[3]);
        Assert.Equal(4, _ai.Requests.Count);
        Assert.Contains("more than fits", (await ActivityAsync(draft)).Wishes.Single().Answer);
    }

    [Fact]
    public async Task One_wish_has_a_limit_too_and_an_old_one_does_not_begin_by_surprise()
    {
        var old = await WishAsync();
        _shop.Factory.Clock.Skip(TimeSpan.FromHours(2));
        await _shop.Owner.SignInAsync(ShopFactory.OwnerEmail, ShopFactory.OwnerPassword);
        _ai.Next(Text("yes"));
        await SetUpAsync("Anthropic", null);
        Assert.False(await WorkAsync());
        Assert.Contains("Ask again", (await ActivityAsync(old)).Wishes.Single().Answer);

        var draft = await WishAsync();
        _ai.Requests.Clear();
        _ai.Tokens = 300_000;
        _ai.Next([.. Enumerable.Repeat(Call("read_design", new { }), 20)]);
        Assert.True(await WorkAsync());
        Assert.Equal(3, _ai.Requests.Count);
        Assert.Contains("one wish may cost", (await ActivityAsync(draft)).Wishes.Single().Answer);
        Assert.Contains("cache_control", _ai.Requests[0]);
    }

    /// <summary>A busy provider did nothing yet, so asking again costs nothing.</summary>
    [Fact]
    public async Task A_provider_that_is_busy_for_a_moment_does_not_end_the_wish()
    {
        _ai.Next(Text("yes"));
        await SetUpAsync("OpenAi", null);
        var draft = await WishAsync();
        _ai.Refuse(429);
        _ai.RefusedOnly = 1;
        _ai.Next(Call("finish", new { answer = "Done." }));
        Assert.True(await WorkAsync());
        Assert.Equal("Done", (await ActivityAsync(draft)).Wishes.Single().Status);
    }

    [Theory]
    [InlineData("https://ai.example/v1?token=secret")]
    [InlineData("https://ai.example:8443/v1")]
    [InlineData("https://user:pass@ai.example/v1")]
    public async Task An_address_has_no_room_for_secrets(string address) => Assert.Contains("https address", (await SetUpAsync("Compatible", address)).Body);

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

    private async Task<bool> WorkAsync(CancellationToken ct = default)
    {
        await using var scope = _shop.Factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IDesignerWork>().DoNextAsync(ct);
    }

    private static Said Text(string text) => new(text, null, null);

    private static Said Call(string tool, object input) => new(null, tool, JsonSerializer.SerializeToNode(input)!.AsObject());

    private sealed record Said(string? Text, string? Tool, JsonObject? Input)
    {
        /// <summary>The answer was longer than allowed.</summary>
        public bool IsCut { get; init; }
    }

    /// <summary>Speaks like Claude or like OpenAI, depending on the address, and says what the test wrote down.</summary>
    private sealed class FakeAi : HttpMessageHandler
    {
        private readonly Queue<Said> _next = new();
        private int? _refusal;

        /// <summary>Happens while the provider answers. Gets the number of the request.</summary>
        public Func<int, Task>? During { get; set; }
        public bool IsSlow { get; set; }
        public int Tokens { get; set; } = 1;
        public int RefusedOnly { get; set; } = int.MaxValue;
        public List<string> Requests { get; } = [];
        public List<string> Keys { get; } = [];

        public void Next(params Said[] said) => Array.ForEach(said, _next.Enqueue);

        public void Refuse(int status) => _refusal = status;

        public void Clear() => _next.Clear();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var isClaude = request.RequestUri!.AbsolutePath.EndsWith("/messages", StringComparison.Ordinal);
            if (_refusal is { } status && RefusedOnly-- > 0)
            {
                return new HttpResponseMessage((HttpStatusCode)status) { Content = Json(new { type = "error", error = new { type = "some_error", message = $"echo {Key}" } }) };
            }

            Requests.Add(await request.Content!.ReadAsStringAsync(cancellationToken));
            Keys.Add($"{request.Headers.Authorization!.Parameter} for {request.RequestUri.Host}");
            if (During is not null)
            {
                await During(Requests.Count);
            }

            await Task.Delay(IsSlow ? Timeout.InfiniteTimeSpan : TimeSpan.Zero, cancellationToken);
            var (said, id) = (_next.Dequeue(), $"call-{Requests.Count}");
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = Json(isClaude
                    ? new
                    {
                        id = "msg", type = "message", role = "assistant", model = "some-model", stop_reason = said.IsCut ? "max_tokens" : said.Tool is null ? "end_turn" : "tool_use", stop_sequence = (string?)null,
                        usage = new { input_tokens = Tokens, output_tokens = 1 },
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
                                index = 0, finish_reason = said.IsCut ? "length" : said.Tool is null ? "stop" : "tool_calls",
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
