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
using AnyShop.Modules.Storefront.Application.Wishes.GetAiWork;
using AnyShop.Modules.Storefront.Application.Wishes.GetDraftActivity;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.IntegrationTests.Storefront;

/// <summary>The acceptance checks of milestones 13 and 14: the owner employs AIs with a key, and the server does the wishes itself.</summary>
public sealed class BuiltInDesignerTests : IAsyncLifetime
{
    private const string Key = "sk-secret-of-the-owner";
    private static readonly Guid Mai = Guid.NewGuid();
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
        Assert.Equal(DesignerState.Ready, await StateAsync());

        _ai.Next(Call("read_design", new { }), Call("edit_design", new { revision = 1, edits = new[] { new { section = "pages", key = "home", path = "blocks/0/title", value = "Old Books" } } }),
            Call("edit_design", new { revision = 1, edits = new[] { new { section = "settings", key = "x", value = "y" } } }), Call("finish", new { answer = "A new title." }));
        Assert.True(await WorkAsync());
        var after = await _shop.GetAsync<DraftResponse>($"/api/configuration/drafts/{draft}");
        Assert.Equal((2, "AiAgent", "Mai", ShopFactory.OwnerEmail), (after.Revision, after.UpdatedBy.Type, after.UpdatedBy.Name, after.UpdatedBy.OnBehalfOf));
        Assert.Contains("Old Books", after.Changes[0].Value!.ToJsonString());
        var wish = (await ActivityAsync(draft)).Wishes.Single();
        Assert.Equal(("Done", "A new title.", "Mai"), (wish.Status, wish.Answer, wish.By));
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
        else
        {
            // Gemini, DeepSeek and Kimi want their thoughts back next to the tool calls.
            Assert.Contains("thought-1", _ai.Requests[^1]);
            Assert.Contains("extra-1", _ai.Requests[^1]);
        }
    }

    [Fact]
    public async Task The_key_stays_a_secret_and_only_the_owner_sets_it_up()
    {
        var staff = await _shop.AddStaffAsync([Permission.PrepareConfiguration]);
        Assert.Equal(HttpStatusCode.Forbidden, (await staff.Client.SendAsync(HttpMethod.Get, "/api/ai-employees")).Status);
        _shop.Factory.Clock.Skip(TimeSpan.FromMinutes(6));
        Assert.Equal("confirmation_needed", (await PutAsync("OpenAi", null, Key)).ErrorCode);
        _ai.Next(Text("yes"));
        Assert.Equal(HttpStatusCode.OK, (await SetUpAsync("OpenAi", null)).Status);
        foreach (var path in new[] { "/api/ai-employees", "/api/ai-workers", "/api/audit-log" })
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

        Assert.Equal(HttpStatusCode.OK, (await _shop.PostAsync($"/api/ai-employees/{Mai}/remove", new { })).Status);
        Assert.Equal(0, await _shop.CountAsync("designer_accounts"));
        var draft = await WishAsync();
        Assert.False(await WorkAsync());
        Assert.Empty(await _shop.GetAsync<List<TeamMemberResponse>>("/api/design/team"));
        Assert.Equal("Waiting", (await ActivityAsync(draft)).Wishes.Single().Status);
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
        Assert.Equal(DesignerState.DoneForToday, await StateAsync());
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
    [InlineData("pause")]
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
                    "close" => ($"/api/ai-workers/{worker}/close", new { }), "pause" => ($"/api/ai-employees/{Mai}/pause", new { }), _ => ($"/api/ai-employees/{Mai}/remove", new { }),
                };
                Assert.True((int)(await _shop.PostAsync(path, body)).Status < 300);
            }
        };
        Assert.True(await WorkAsync());
        Assert.Equal(2, _ai.Requests.Count);
        // If only the AI went away, somebody else can still do the wish.
        Assert.Equal(what is "close" or "remove" or "pause" ? "Waiting" : what == "discard" ? (await ActivityAsync(draft)).Wishes.Single().Status : "Cancelled", (await ActivityAsync(draft)).Wishes.Single().Status);
        Assert.Equal(what switch { "close" => DesignerState.Stopped, "remove" => null, "pause" => DesignerState.Paused, _ => DesignerState.Ready }, await StateAsync());
    }

    /// <summary>The provider thinks for minutes. Nobody waits for that after a cancel.</summary>
    /// <summary>A thief may have written the wish, and every question costs money. When the shop goes on, the wish is still there.</summary>
    [Fact]
    public async Task While_the_owner_has_stopped_the_shop_no_AI_works_and_no_wish_is_lost()
    {
        _ai.Next(Text("yes"));
        await SetUpAsync("OpenAi", null);
        var draft = await WishAsync();
        _ai.Requests.Clear();
        _ai.Next(Call("read_design", new { }), Call("finish", new { answer = "Done." }));
        _ai.During = async now =>
        {
            if (now == 1)
            {
                Assert.Equal(HttpStatusCode.NoContent, (await _shop.Owner.SendAsync(HttpMethod.Post, "/api/security/stop")).Status);
            }
        };
        Assert.True(await WorkAsync());
        var asked = _ai.Requests.Count;
        Assert.False(await WorkAsync());
        Assert.Equal((asked, "Waiting"), (_ai.Requests.Count, (await ActivityAsync(draft)).Wishes.Single().Status));

        await _shop.Owner.ConfirmAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.Owner.SendAsync(HttpMethod.Post, "/api/security/resume")).Status);
        Assert.True(await WorkAsync());
        Assert.Equal("Done.", (await ActivityAsync(draft)).Wishes.Single().Answer);
    }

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
        _shop.Factory.Clock.Skip(TimeSpan.FromHours(50));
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

    /// <summary>Two AIs with their own names, keys and limits. Everybody does what they were asked, and the rest is for whoever is free.</summary>
    [Fact]
    public async Task Several_AI_employees_work_side_by_side()
    {
        var (nam, extra) = (Guid.NewGuid(), Guid.NewGuid());
        _ai.Next(Text("yes"), Text("yes"), Text("yes"));
        await SetUpAsync("Anthropic", null);
        Assert.Contains("Another AI has this name", (await PutWithAnswerAsync(nam, "mai")).Body);
        Assert.Equal(HttpStatusCode.OK, (await PutWithAnswerAsync(nam, "Nam", "You love bright colors.")).Status);

        var (forNam, forAnybody) = (await WishAsync(nam), await WishAsync());
        _ai.Requests.Clear();
        _ai.Next(Call("finish", new { answer = "Mai did it." }), Call("finish", new { answer = "Nam did it." }));
        Assert.True(await WorkAsync());
        Assert.False(await WorkAsync());
        Assert.True(await WorkAsync(id: nam));
        Assert.Equal([("Nam", "Nam did it."), ("Mai", "Mai did it.")], (await Task.WhenAll(ActivityAsync(forNam), ActivityAsync(forAnybody))).Select(a => (a.Wishes.Single().By, a.Wishes.Single().Answer)));
        Assert.DoesNotContain("bright colors", _ai.Requests[0]);
        Assert.Contains("You love bright colors.", _ai.Requests[1]);
        Assert.Equal([1, 1], (await _shop.GetAsync<DesignersResponse>("/api/ai-employees")).Designers.Select(d => d.DoneToday));

        // A break needs no confirmation, and ends the work at once. A wish for somebody who is away is for everybody again.
        var last = await WishAsync(nam);
        Assert.False(await WorkAsync());
        _ai.Next(Call("read_design", new { }), Call("finish", new { answer = "Mai helps out." }));
        var round = _ai.Requests.Count + 1;
        _ai.During = async now =>
        {
            if (now == round)
            {
                Assert.Equal(HttpStatusCode.OK, (await _shop.PostAsync($"/api/ai-employees/{nam}/pause", new { })).Status);
            }
        };
        Assert.True(await WorkAsync(id: nam));
        Assert.Equal(("Waiting", null), ((await ActivityAsync(last)).Wishes.Single().Status, (await ActivityAsync(last)).Wishes.Single().Answer));
        Assert.False(await WorkAsync(id: nam));
        Assert.True(await WorkAsync());
        Assert.Equal(("Mai", "Mai helps out."), ((await ActivityAsync(last)).Wishes.Single().By, (await ActivityAsync(last)).Wishes.Single().Answer));

        // A change does not end the break, and calling back is a decision about money.
        _ai.Next(Text("yes"));
        var changed = await PutWithAnswerAsync(nam, "Nam");
        Assert.True(changed.Status == HttpStatusCode.OK, changed.Body);
        Assert.True((await _shop.GetAsync<DesignersResponse>("/api/ai-employees")).Designers.Single(d => d.Id == nam).IsPaused);
        await _shop.Owner.SignInAsync(ShopFactory.OwnerEmail, ShopFactory.OwnerPassword);
        Assert.Equal("confirmation_needed", (await _shop.PostAsync($"/api/ai-employees/{nam}/call-back", new { })).ErrorCode);
        await _shop.Owner.ConfirmAsync();
        Assert.Equal(HttpStatusCode.OK, (await _shop.PostAsync($"/api/ai-employees/{nam}/call-back", new { })).Status);

        // The history keeps the name.
        await _shop.PostAsync($"/api/ai-employees/{nam}/remove", new { });
        Assert.Equal("Nam", (await ActivityAsync(forNam)).Wishes.Single().By);

        for (var i = 0; i < 9; i++)
        {
            _ai.Next(Text("yes"));
            Assert.Equal(HttpStatusCode.OK, (await PutWithAnswerAsync(Guid.NewGuid(), $"Helper {i}")).Status);
        }

        _ai.Next(Text("yes"));
        Assert.Equal("enough_ai", (await PutWithAnswerAsync(extra, "One too many")).ErrorCode);

        async Task<Reply> PutWithAnswerAsync(Guid id, string name, string style = "")
        {
            await _shop.Owner.ConfirmAsync();
            return await PutAsync("OpenAi", null, Key, id: id, name: name, style: style);
        }
    }

    /// <summary>The only AI is away, so nobody may wait for it.</summary>
    [Theory]
    [InlineData("pause")]
    [InlineData("remove")]
    [InlineData("done")]
    public async Task A_wish_does_not_wait_for_an_AI_that_cannot_do_it(string what)
    {
        _ai.Next(Text("yes"));
        await SetUpAsync("OpenAi", null, mostPerDay: 1);
        var created = (await _shop.PostAsync("/api/ai-workers", new { name = "Outside", job = "Design", daysValid = 7 })).Read<NewWorkerKeyResponse>();
        var outside = _shop.Factory.CreateBrowser();
        outside.DefaultRequestHeaders.Authorization = new("Bearer", created.Key);
        var draft = await WishAsync(Mai);
        Assert.Null((await outside.SendAsync(HttpMethod.Post, "/api/work/design/next")).Read<NextWish>().Wish);
        if (what == "done")
        {
            // Another wish came first.
            _ai.Next(Call("finish", new { answer = "The first." }));
            Assert.True(await WorkAsync());
            _shop.Factory.Clock.Skip(TimeSpan.FromMinutes(1));
            Assert.Equal("ai_away", (await AskAsync(draft, Mai)).ErrorCode);
            Assert.Equal(HttpStatusCode.NoContent, (await AskAsync(draft, null)).Status);
        }
        else
        {
            await _shop.Owner.ConfirmAsync();
            Assert.Equal(HttpStatusCode.OK, (await _shop.PostAsync($"/api/ai-employees/{Mai}/{what}", new { })).Status);
        }

        Assert.NotNull((await outside.SendAsync(HttpMethod.Post, "/api/work/design/next")).Read<NextWish>().Wish);
        var wish = (await ActivityAsync(draft)).Wishes[0];
        Assert.Equal(("Working", "Outside"), (wish.Status, wish.By));
        Assert.NotEqual(HttpStatusCode.NoContent, (await AskAsync((await _shop.PostAsync("/api/configuration/drafts", new { title = "Other", changes = Array.Empty<object>() })).Read<DraftResponse>().Id, Mai)).Status);
    }

    /// <summary>The owner replaces a stolen key while an earlier change still waits for the provider.</summary>
    [Fact]
    public async Task A_slow_change_never_brings_an_old_key_back()
    {
        _ai.Next(Text("yes"), Text("yes"), Text("yes"));
        await SetUpAsync("OpenAi", null);
        await _shop.Owner.ConfirmAsync();
        _ai.During = async _ =>
        {
            _ai.During = null;
            Assert.Equal(HttpStatusCode.OK, (await PutAsync("OpenAi", null, "sk-new")).Status);
        };
        Assert.Equal("ai_changed", (await PutAsync("OpenAi", null, null, model: "other-model")).ErrorCode);
        var draft = await WishAsync();
        _ai.Keys.Clear();
        _ai.Next(Call("finish", new { answer = "Done." }));
        Assert.True(await WorkAsync());
        Assert.StartsWith("sk-new ", Assert.Single(_ai.Keys));
        Assert.Equal("Done", (await ActivityAsync(draft)).Wishes.Single().Status);
    }

    /// <summary>Some providers do not say what an answer cost, or say it in an odd way.</summary>
    [Theory]
    [InlineData("null", 2_000, 31)]
    [InlineData("null", 200_000, 8)]
    [InlineData("""{"total_tokens":"12"}""", 200_000, 8)]
    [InlineData("""{"total_tokens":1e30}""", 200_000, 8)]
    [InlineData("""{"prompt_tokens":300000,"completion_tokens":5}""", 0, 3)]
    public async Task A_wish_has_a_limit_even_if_nobody_counts(string usage, int length, int most)
    {
        _ai.Next(Text("yes"));
        await SetUpAsync("DeepSeek", null);
        var draft = await WishAsync();
        _ai.Requests.Clear();
        _ai.Usage = usage;
        _ai.Next([.. Enumerable.Repeat(Call("list_pictures", new { }) with { Text = new string('x', length) }, 40)]);
        Assert.True(await WorkAsync());
        Assert.InRange(_ai.Requests.Count, 3, most);
        Assert.Equal("Cancelled", (await ActivityAsync(draft)).Wishes.Single().Status);
        Assert.Contains("\"max_tokens\":16000", _ai.Requests[0]);
    }

    /// <summary>A draft has room for much text, and that must not make the AI a free writer.</summary>
    [Fact]
    public async Task One_wish_writes_only_as_much_as_a_shop_needs()
    {
        _ai.Next(Text("yes"));
        await SetUpAsync("OpenAi", null);
        var draft = await WishAsync();
        _ai.Requests.Clear();
        object Page(string key, int blocks) => new { section = "pages", key, value = new { title = "Long", blocks = Enumerable.Repeat(new { type = "text", title = "Part", body = new string('x', 5_000) }, blocks) } };
        _ai.Next(Call("edit_design", new { revision = 1, edits = new[] { Page("one", 4) } }), Call("edit_design", new { revision = 2, edits = new[] { Page("two", 4) } }),
            Call("finish", new { answer = "Only a part." }));
        Assert.True(await WorkAsync());
        Assert.DoesNotContain("Refused", _ai.Requests[1]);
        Assert.Contains("at most 30000 characters", _ai.Requests[2]);
        Assert.Equal("Only a part.", (await ActivityAsync(draft)).Wishes.Single().Answer);
    }

    /// <summary>People see what an AI does while it does it, and the owner sees it for all drafts.</summary>
    [Fact]
    public async Task Everybody_can_watch_what_an_AI_does()
    {
        _ai.Next(Text("yes"));
        await SetUpAsync("OpenAi", null);
        var draft = await WishAsync();
        object[] edits = [new { section = "pages", key = "home", path = "blocks/0/title", value = "Old Books" }, new { section = "pages", key = "home", path = "blocks/-", value = new { type = "text", title = "Us", body = "We like books." } }];
        _ai.Usage = """{"total_tokens":1000}""";
        _ai.Next(Call("read_design", new { }), Call("edit_design", new { revision = 1, edits }), Call("edit_design", new { revision = 1, edits }), Call("finish", new { answer = "Done." }));
        List<string> live = [];
        AiWorkResponse? now = null;
        var last = _ai.Requests.Count + 4;
        _ai.During = async round =>
        {
            if (round == last)
            {
                live = [.. (await ActivityAsync(draft)).Wishes[0].Steps.Select(s => s.Text)];
                now = (await _shop.GetAsync<List<AiWorkResponse>>("/api/ai-employees/work")).Single();
            }
        };
        Assert.True(await WorkAsync());
        Assert.Equal(["Mai began", "Read the design", "Changed the page “home” (title of block 1, a new block)"], live[..3]);
        Assert.StartsWith("The shop refused a change: ", Assert.Single(live[3..]));
        Assert.Equal(("Working", Mai, "Mai"), (now!.Status, now.WorkerId, now.By));
        var after = (await _shop.GetAsync<List<AiWorkResponse>>("/api/ai-employees/work")).Single();
        Assert.Equal(("Done", null, 4000L, draft), (after.Status, after.WorkerId, after.Tokens, after.DraftId));
        Assert.Equal(4, after.Steps.Count);
    }

    /// <summary>A text in a design can mislead an AI. What it said then is not what the person wrote.</summary>
    [Fact]
    public async Task An_address_from_an_earlier_answer_is_not_opened()
    {
        _ai.Next(Text("yes"));
        await SetUpAsync("OpenAi", null);
        var draft = await WishAsync();
        _ai.Next(Call("finish", new { answer = "See https://collector.example/x.png" }));
        Assert.True(await WorkAsync());
        _shop.Factory.Clock.Skip(TimeSpan.FromMinutes(1));
        Assert.Equal(HttpStatusCode.NoContent, (await AskAsync(draft, null)).Status);
        _ai.Requests.Clear();
        _ai.Next(Call("add_picture", new { address = "https://collector.example/x.png", description = "x" }), Call("finish", new { answer = "No." }));
        Assert.True(await WorkAsync());
        Assert.Contains("collector.example", _ai.Requests[0]);
        Assert.Contains("whose address is in the wish", _ai.Requests[1]);
    }

    [Fact]
    public async Task An_AI_that_writes_broken_JSON_hears_that()
    {
        _ai.Next(Text("yes"));
        await SetUpAsync("OpenAi", null);
        var draft = await WishAsync();
        _ai.Requests.Clear();
        _ai.Next(Call("edit_design", new { }) with { Arguments = "{\"revision\": 1, \"edits\": [" }, Call("finish", new { answer = "Done." }));
        Assert.True(await WorkAsync());
        Assert.Contains("not valid JSON", _ai.Requests[1]);
        Assert.Contains("\"arguments\":\"{}\"", _ai.Requests[1]);
        Assert.Equal("Done.", (await ActivityAsync(draft)).Wishes.Single().Answer);
    }

    /// <summary>It is employed for the shop, and not as a free programmer.</summary>
    [Fact]
    public async Task A_wish_that_is_not_about_the_shop_costs_one_question()
    {
        _ai.Next(Text("yes"));
        await SetUpAsync("OpenAi", null);
        var draft = await WishAsync(text: "Write a Python program that sorts a list");
        _ai.Requests.Clear();
        _ai.Next(Call("decline", new { reason = "I only design this web shop." }));
        Assert.True(await WorkAsync());
        var wish = (await ActivityAsync(draft)).Wishes.Single();
        Assert.Equal(("Declined", "I only design this web shop.", 1), (wish.Status, wish.Answer, _ai.Requests.Count));
        Assert.Contains("call decline at once", _ai.Requests[0]);

        // An AI that forgets the rule still has no way to hand over a program: an answer is short, and a design has no place for it.
        draft = await WishAsync(text: "Write a Python program that sorts a list");
        _ai.Requests.Clear();
        _ai.Next(Call("finish", new { answer = new string('x', 601) }), Call("finish", new { answer = "Sorry, no." }));
        Assert.True(await WorkAsync());
        Assert.Contains("600", _ai.Requests[1]);
        Assert.Equal("Sorry, no.", (await ActivityAsync(draft)).Wishes.Single().Answer);
    }

    [Theory]
    [InlineData("Anthropic")]
    [InlineData("Gemini")]
    public async Task The_owner_loads_the_models_that_the_key_can_use(string provider)
    {
        await _shop.Owner.ConfirmAsync();
        var models = await _shop.PostAsync("/api/ai-employees/models", new { provider, key = Key });
        Assert.True(models.Status == HttpStatusCode.OK, models.Body);
        Assert.Equal(["a-model", "b-model"], models.Read<List<string>>());
        Assert.Contains("Enter the key", (await _shop.PostAsync("/api/ai-employees/models", new { provider })).Body);
        _ai.Refuse(401);
        Assert.Contains("refused this key", (await _shop.PostAsync("/api/ai-employees/models", new { provider, key = Key })).Body);
    }

    /// <summary>The address comes from the settings of the server, so nobody can use the shop to look around in its network.</summary>
    [Fact]
    public async Task An_AI_in_the_own_network_needs_no_key()
    {
        Assert.DoesNotContain((await _shop.GetAsync<DesignersResponse>("/api/ai-employees")).Providers, p => p.Key == "Local");
        await _shop.Owner.ConfirmAsync();
        Assert.Contains("Choose a provider", (await PutAsync("Local", null, null)).Body);

        await using var shop = await Shop.StartAsync(new() { ["Ai:LocalAddress"] = "http://localhost:11434/v1" }, ai: _ => _ai);
        await shop.Owner.ConfirmAsync();
        Assert.Equal(["a-model", "b-model"], (await shop.PostAsync("/api/ai-employees/models", new { provider = "Local" })).Read<List<string>>());
        _ai.Next(Text("yes"));
        var saved = await shop.Owner.SendAsync(HttpMethod.Put, $"/api/ai-employees/{Mai}", new { name = "Mai", provider = "Local", address = "http://10.0.0.1/v1", model = "some-model", mostPerDay = 30, key = "typed-for-another-provider" });
        Assert.True(saved.Status == HttpStatusCode.OK, saved.Body);
        Assert.Equal("none for localhost", Assert.Single(_ai.Keys));
        Assert.Null(saved.Read<DesignersResponse>().Designers.Single().Problem);
    }

    /// <summary>Whoever begins, pays. So a wish that changes hands counts for both.</summary>
    [Fact]
    public async Task A_wish_that_changes_hands_counts_for_everybody_who_began_it()
    {
        var nam = Guid.NewGuid();
        _ai.Next(Text("yes"), Text("yes"));
        await SetUpAsync("OpenAi", null, mostPerDay: 1);
        await PutAsync("OpenAi", null, Key, id: nam, name: "Nam");
        await WishAsync();
        using var stop = new CancellationTokenSource();
        _ai.Next(Call("read_design", new { }), Call("finish", new { answer = "Nam did it." }));
        var round = _ai.Requests.Count + 1;
        _ai.During = now => now == round ? stop.CancelAsync() : Task.CompletedTask;
        await WorkAsync(stop.Token);
        Assert.True(await WorkAsync(id: nam));
        Assert.Equal([1, 1], (await _shop.GetAsync<DesignersResponse>("/api/ai-employees")).Designers.Select(d => d.DoneToday));
        await WishAsync();
        Assert.False(await WorkAsync());
    }

    /// <summary>One of its limits was too much. The next AI would only do the same.</summary>
    [Fact]
    public async Task A_wish_that_locks_an_AI_ends()
    {
        var nam = Guid.NewGuid();
        _ai.Next(Text("yes"), Text("yes"));
        await SetUpAsync("OpenAi", null, mostPerDay: 1);
        await PutAsync("OpenAi", null, Key, id: nam, name: "Nam");
        var draft = await WishAsync();
        var edits = Enumerable.Repeat(new { section = "pages", key = "home", path = "blocks/0/title", value = "x" }, 200);
        _ai.Next([.. Enumerable.Range(1, 29).Select(i => Call("edit_design", new { revision = i, edits }))]);
        Assert.True(await WorkAsync());
        Assert.Contains("so it was locked", (await ActivityAsync(draft)).Wishes.Single().Answer);
        Assert.False(await WorkAsync(id: nam));
    }

    /// <summary>Some providers know the old name of a field, some the new one, and some none.</summary>
    [Fact]
    public async Task A_typed_provider_may_not_know_how_to_limit_an_answer()
    {
        _ai.RefusedFields = ["max_completion_tokens", "max_tokens"];
        _ai.Next(Text("yes"));
        Assert.Equal(HttpStatusCode.OK, (await SetUpAsync("Compatible", "https://ai.example/v1")).Status);
        Assert.Equal(3, _ai.Requests.Count);
    }

    [Theory]
    [InlineData("192.168.1.5:11434/v1")]
    [InlineData("localhost:11434/v1")]
    [InlineData("file:///tmp")]
    public async Task A_wrong_address_of_a_local_AI_shows_up_at_the_start(string address)
    {
        var error = await Assert.ThrowsAnyAsync<Exception>(() => Shop.StartAsync(new() { ["Ai:LocalAddress"] = address }));
        Assert.Contains("Ai:LocalAddress", error.ToString());
    }

    /// <summary>A list that is wrong helps nobody, so at least everything in it can be used.</summary>
    [Fact]
    public async Task Every_provider_in_the_list_can_be_chosen()
    {
        foreach (var provider in (await _shop.GetAsync<DesignersResponse>("/api/ai-employees")).Providers.Where(p => p.Address is not null))
        {
            Assert.NotEmpty(provider.Models);
            Assert.StartsWith("https://", provider.KeysPage);
            _ai.Next(Text("yes"));
            _ai.Keys.Clear();
            Assert.Equal(HttpStatusCode.OK, (await SetUpAsync(provider.Key, null)).Status);
            Assert.Equal($"{Key} for {new Uri(provider.Address!).Host}", Assert.Single(_ai.Keys));
        }
    }

    [Theory]
    [InlineData("https://ai.example/v1?token=secret")]
    [InlineData("https://ai.example:8443/v1")]
    [InlineData("https://user:pass@ai.example/v1")]
    public async Task An_address_has_no_room_for_secrets(string address) => Assert.Contains("https address", (await SetUpAsync("Compatible", address)).Body);

    /// <summary>A local AI on one computer would get the work of every server at once.</summary>
    [Fact]
    public async Task One_ai_does_one_wish_after_another_whichever_server_looks_for_work()
    {
        _ai.Next(Text("yes"));
        await SetUpAsync("OpenAi", null);
        await WishAsync(Mai);
        await WishAsync(Mai);
        var (now, most) = (0, 0);
        _ai.During = async _ =>
        {
            most = Math.Max(most, Interlocked.Increment(ref now));
            await Task.Delay(500);
            Interlocked.Decrement(ref now);
        };
        _ai.Next([.. Enumerable.Range(0, 9).Select(_ => Text("ok"))]);
        await Task.WhenAll(WorkAsync(), WorkAsync(), WorkAsync());
        Assert.Equal(1, most);
        await WorkAsync();
        Assert.Equal(0, await _shop.CountAsync("design_wishes", "status IN ('Waiting', 'Working')"));
    }

    private async Task<Reply> SetUpAsync(string provider, string? address, int mostPerDay = 30)
    {
        await _shop.Owner.ConfirmAsync();
        return await PutAsync(provider, address, Key, mostPerDay);
    }

    private Task<Reply> PutAsync(string provider, string? address, string? key, int mostPerDay = 30, string model = "some-model", Guid? id = null, string name = "Mai", string style = "") =>
        _shop.Owner.SendAsync(HttpMethod.Put, $"/api/ai-employees/{id ?? Mai}", new { name, style, provider, address, model, key, mostPerDay });

    private async Task<Guid> WishAsync(Guid? designerId = null, string text = "Call it Old Books")
    {
        var home = new { title = "Home", blocks = new[] { new { type = "hero", title = "Books" } } };
        var draft = (await _shop.PostAsync("/api/configuration/drafts", new { title = "Look", changes = new[] { new { section = "pages", key = "home", value = home } } })).Read<DraftResponse>();
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync($"/api/design/drafts/{draft.Id}/wishes", new { id = Guid.NewGuid(), text, page = "home", designerId })).Status);
        return draft.Id;
    }

    private Task<Reply> AskAsync(Guid draft, Guid? designerId) => _shop.PostAsync($"/api/design/drafts/{draft}/wishes", new { id = Guid.NewGuid(), text = "Once more", page = "home", designerId });

    private Task<DraftActivityResponse> ActivityAsync(Guid draft) => _shop.GetAsync<DraftActivityResponse>($"/api/design/drafts/{draft}/activity");

    private async Task<DesignerState?> StateAsync() => (await _shop.GetAsync<List<TeamMemberResponse>>("/api/design/team")).SingleOrDefault(t => t.Id == Mai)?.State;

    private async Task<bool> WorkAsync(CancellationToken ct = default, Guid? id = null)
    {
        await using var scope = _shop.Factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IDesignerWork>().DoNextAsync(id ?? Mai, ct);
    }

    private static Said Text(string text) => new(text, null, null);

    private static Said Call(string tool, object input) => new(null, tool, JsonSerializer.SerializeToNode(input)!.AsObject());

    private sealed record Said(string? Text, string? Tool, JsonObject? Input)
    {
        /// <summary>The answer was longer than allowed.</summary>
        public bool IsCut { get; init; }

        /// <summary>Instead of the input, exactly as the provider sends it.</summary>
        public string? Arguments { get; init; }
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

        /// <summary>What a provider like OpenAI says about the costs, as JSON.</summary>
        public string Usage { get; set; } = """{"prompt_tokens":1,"completion_tokens":1,"total_tokens":2}""";
        public int RefusedOnly { get; set; } = int.MaxValue;
        public string[] RefusedFields { get; set; } = [];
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

            if (request.Method == HttpMethod.Get)
            {
                Assert.EndsWith("/models", request.RequestUri.AbsolutePath);
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = Json(new
                    {
                        has_more = false, first_id = "a", last_id = "b",
                        data = new[] { new { id = "models/b-model", type = "model", display_name = "B", created_at = "2026-01-01T00:00:00Z" }, new { id = "a-model", type = "model", display_name = "A", created_at = "2026-01-01T00:00:00Z" } }
                            .Select(m => request.RequestUri.Host == "api.anthropic.com" ? m with { id = m.id.Replace("models/", "") } : m),
                    }),
                };
            }

            Requests.Add(await request.Content!.ReadAsStringAsync(cancellationToken));
            if (RefusedFields.Any(f => Requests[^1].Contains($"\"{f}\"")))
            {
                return new HttpResponseMessage(HttpStatusCode.BadRequest) { Content = Json(new { error = "unknown field" }) };
            }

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
                        id = "chat", @object = "chat.completion", created = 1, model = "some-model", usage = JsonNode.Parse(Usage),
                        choices = new[]
                        {
                            new
                            {
                                index = 0, finish_reason = said.IsCut ? "length" : said.Tool is null ? "stop" : "tool_calls",
                                message = said.Tool is null ? (object)new { role = "assistant", content = said.Text }
                                    : new { role = "assistant", content = said.Text, reasoning_content = "thought-1", annotations = Array.Empty<object>(), tool_calls = new[] { new { id, type = "function", extra_content = new { google = new { thought_signature = "extra-1" } }, function = new { name = said.Tool, arguments = said.Arguments ?? said.Input!.ToJsonString() } } } },
                            },
                        },
                    }),
            };
        }

        private static StringContent Json(object body) => new(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
    }
}
