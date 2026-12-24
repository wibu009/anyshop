using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Nodes;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Configuration.Application.Drafts.GetDraft;
using AnyShop.Modules.Identity.Application.Workers.CreateAiWorker;
using AnyShop.Modules.Storefront.Application.Front.OpenSharedDraft;
using AnyShop.Modules.Storefront.Application.Media;
using AnyShop.Modules.Storefront.Application.Wishes;
using AnyShop.Modules.Storefront.Application.Wishes.GetDraftActivity;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.IntegrationTests.Storefront;

/// <summary>The milestone 12 acceptance check: a person wishes, an AI worker changes the draft and sees it, and only a person publishes.</summary>
public sealed class AiDesignTests : IAsyncLifetime
{
    private static readonly object Home = new
    {
        title = "Home", blocks = new object[] { new { type = "hero", title = "Books" }, new { type = "text", title = "About us", text = "We sell books." } },
    };

    private Shop _shop = null!;
    private HttpClient _worker = null!;

    public async ValueTask InitializeAsync()
    {
        _shop = await Shop.StartAsync();
        _worker = await HireAsync("Designer");
    }

    public ValueTask DisposeAsync() => _shop.DisposeAsync();

    [Fact]
    public async Task A_person_wishes_the_worker_designs_and_only_a_person_publishes()
    {
        var draft = await DraftAsync();
        Assert.Contains("You are the designer", (await _worker.SendAsync(HttpMethod.Get, "/api/work/design")).Body);
        Assert.Null((await NextAsync(_worker)).Wish);
        var id = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.NoContent, (await WishAsync(draft.Id, "Make it warm and call it Old Books", id)).Status);
        // The answer got lost, and the browser asks again.
        Assert.Equal(HttpStatusCode.NoContent, (await WishAsync(draft.Id, "Make it warm and call it Old Books", id)).Status);
        Assert.Equal("wish_open", (await WishAsync(draft.Id, "And blue")).ErrorCode);

        var wish = (await NextAsync(_worker)).Wish!;
        Assert.Equal((id, "Make it warm and call it Old Books", "home"), (wish.Id, wish.Text, wish.Page));
        var design = await DesignAsync(id);
        Assert.Equal("Books", design.Design["pages"]["home"]["blocks"]![0]!["title"]!.ToString());

        var edited = await EditAsync(_worker, id, design.Revision, new { section = "pages", key = "home", path = "blocks/0/title", value = "Old Books" },
            new { section = "pages", key = "home", path = "blocks/+1", value = new { type = "text", title = "Since 1990" } }, new { section = "theme", key = "theme", value = new { accent = "#aa5500" } });
        Assert.True(edited.Status == HttpStatusCode.OK, edited.Body);
        Assert.Equal((design.Revision + 1, 0), (edited.Read<EditedDesign>().Revision, edited.Read<EditedDesign>().Problems.Count));

        // Whoever has the address sees the draft, without an account.
        var visitor = _shop.Factory.CreateBrowser();
        var token = design.Look!.Split("#look=")[1];
        var seen = await visitor.SendAsync(HttpMethod.Post, "/api/web-shop/shared-draft", new { token });
        var page = seen.Read<OpenedDraftResponse>().Draft.Pages.Single(p => p.Key == "home").Page;
        Assert.Equal(["Old Books", "Since 1990", "About us"], page["blocks"]!.AsArray().Select(b => b!["title"]!.ToString()));
        Assert.Equal("#aa5500", seen.Read<OpenedDraftResponse>().Draft.Front.Theme["accent"]!.ToString());

        Assert.Equal(HttpStatusCode.NoContent, (await _worker.SendAsync(HttpMethod.Post, $"/api/work/design/wishes/{id}/done", new { answer = "It is warm now." })).Status);
        var activity = await _shop.GetAsync<DraftActivityResponse>($"/api/design/drafts/{draft.Id}/activity");
        Assert.Equal((design.Revision + 1, "Done", "It is warm now."), (activity.Revision, activity.Wishes.Single().Status, activity.Wishes.Single().Answer));
        Assert.Equal("AiAgent", (await _shop.GetAsync<DraftResponse>($"/api/configuration/drafts/{draft.Id}")).UpdatedBy.Type);

        // It cannot publish, and nothing of the shop changed so far.
        foreach (var action in (string[])["approve", "publish"])
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await _worker.SendAsync(HttpMethod.Post, $"/api/configuration/drafts/{draft.Id}/{action}", new { revision = activity.Revision })).Status);
        }

        Assert.Equal(HttpStatusCode.OK, (await _shop.Owner.DraftActionAsync(draft, "approve", activity.Revision)).Status);
        Assert.Equal(HttpStatusCode.OK, (await _shop.Owner.DraftActionAsync(draft, "publish", activity.Revision)).Status);
        // The link shows nothing any more, and no work is left.
        Assert.Equal(HttpStatusCode.NotFound, (await visitor.SendAsync(HttpMethod.Post, "/api/web-shop/shared-draft", new { token })).Status);
        Assert.Equal("draft_closed", (await WishAsync(draft.Id, "More")).ErrorCode);
    }

    [Fact]
    public async Task A_worker_changes_only_the_design_of_its_own_wish()
    {
        var draft = await DraftAsync();
        var id = Guid.NewGuid();
        await WishAsync(draft.Id, "Please", id);
        Assert.Equal("wish_not_yours", (await EditAsync(_worker, id, 1, new { section = "pages", key = "home", path = "title", value = "x" })).ErrorCode);
        await NextAsync(_worker);
        Assert.Equal(HttpStatusCode.BadRequest, (await EditAsync(_worker, id, 1, new { section = "settings", key = "web-delivery-fee", value = new { value = 0 } })).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await EditAsync(_worker, id, 1, new { section = "pages", key = "home", path = "blocks/7/title", value = "x" })).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await EditAsync(_worker, id, 1, new { section = "pages", key = "home", value = "x" })).Status);

        // A person was faster, so the worker has to read again.
        var other = await HireAsync("Second designer");
        Assert.Null((await NextAsync(other)).Wish);
        var saved = await _shop.Owner.SendAsync(HttpMethod.Put, $"/api/configuration/drafts/{draft.Id}", new { revision = 1, title = "Mine", changes = new[] { new { section = "pages", key = "home", value = Home } } });
        Assert.Equal(HttpStatusCode.OK, saved.Status);
        Assert.Equal("draft_edited", (await EditAsync(_worker, id, 1, new { section = "pages", key = "home", path = "title", value = "x" })).ErrorCode);
        // A mistake is allowed in a draft, and the worker hears about it.
        Assert.NotEmpty((await EditAsync(_worker, id, 2, new { section = "pages", key = "home", path = "blocks/0/layout", value = "nonsense" })).Read<EditedDesign>().Problems);

        // The first worker died. After a while, another one takes over, and the first one has to stop.
        _shop.Factory.Clock.Skip(TimeSpan.FromMinutes(11));
        Assert.Equal(id, (await NextAsync(other)).Wish!.Id);
        Assert.Equal("wish_not_yours", (await EditAsync(_worker, id, 3, new { section = "pages", key = "home", path = "title", value = "x" })).ErrorCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync($"/api/design/wishes/{id}/cancel", new { })).Status);
        Assert.Equal("wish_not_yours", (await _worker.SendAsync(HttpMethod.Post, $"/api/work/design/wishes/{id}/done", new { answer = "Done" })).ErrorCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await other.SendAsync(HttpMethod.Get, "/api/work/reorder/stock")).Status);
    }

    /// <summary>Every try costs the person who runs the AI money.</summary>
    [Fact]
    public async Task A_wish_that_no_worker_can_finish_ends()
    {
        var draft = await DraftAsync();
        await WishAsync(draft.Id, "Something impossible");
        for (var i = 0; i < 6; i++)
        {
            Assert.NotNull((await NextAsync(_worker)).Wish);
        }

        Assert.Null((await NextAsync(_worker)).Wish);
        var wish = (await _shop.GetAsync<DraftActivityResponse>($"/api/design/drafts/{draft.Id}/activity")).Wishes.Single();
        Assert.Equal("Cancelled", wish.Status);
        Assert.Contains("never finished", wish.Answer);
    }

    [Fact]
    public async Task A_worker_says_no_to_a_wish_that_is_not_about_the_shop()
    {
        var draft = await DraftAsync();
        var id = Guid.NewGuid();
        await WishAsync(draft.Id, "Do my homework", id);
        await NextAsync(_worker);
        Assert.Equal(HttpStatusCode.NoContent, (await _worker.SendAsync(HttpMethod.Post, $"/api/work/design/wishes/{id}/decline", new { reason = "I only design this shop." })).Status);
        var wish = (await _shop.GetAsync<DraftActivityResponse>($"/api/design/drafts/{draft.Id}/activity")).Wishes.Single();
        Assert.Equal(("Declined", "I only design this shop."), (wish.Status, wish.Answer));
        Assert.Null((await NextAsync(_worker)).Wish);
    }

    [Fact]
    public async Task A_wish_that_nobody_expects_any_more_never_happens()
    {
        var draft = await DraftAsync();
        await WishAsync(draft.Id, "Old wish", Guid.NewGuid());
        await _shop.Database.ExecuteAsync("UPDATE design_wishes SET moved_at = moved_at - INTERVAL '3 days'");
        Assert.Null((await NextAsync(_worker)).Wish);
        Assert.Contains("Ask again", (await _shop.GetAsync<DraftActivityResponse>($"/api/design/drafts/{draft.Id}/activity")).Wishes.Single().Answer);
    }

    [Fact]
    public async Task Two_workers_never_get_the_same_wish()
    {
        var other = await HireAsync("Second designer");
        for (var round = 0; round < 5; round++)
        {
            var draft = await DraftAsync();
            await WishAsync(draft.Id, "Please");
            var taken = await Task.WhenAll(NextAsync(_worker), NextAsync(other));
            var wish = Assert.Single(taken, t => t.Wish is not null).Wish!;
            Assert.Equal(HttpStatusCode.NoContent, (await _shop.PostAsync($"/api/design/wishes/{wish.Id}/cancel", new { })).Status);
        }
    }

    [Fact]
    public async Task A_link_to_a_draft_ends_and_cannot_be_made_up()
    {
        var draft = await DraftAsync();
        var link = JsonNode.Parse((await _shop.PostAsync($"/api/design/drafts/{draft.Id}/link", new { })).Body)!["address"]!.ToString();
        var token = link.Split("#look=")[1];
        var visitor = _shop.Factory.CreateBrowser();
        Task<Reply> OpenAsync(string? t) => visitor.SendAsync(HttpMethod.Post, "/api/web-shop/shared-draft", new { token = t });
        Assert.Equal(HttpStatusCode.OK, (await OpenAsync(token)).Status);
        foreach (var wrong in (string?[])[null, "", "x", new string('a', 5000), (token[0] == 'A' ? "B" : "A") + token[1..], token[..^6] + "AAAA.."])
        {
            Assert.Equal(HttpStatusCode.NotFound, (await OpenAsync(wrong)).Status);
        }

        // It opens the draft, and nothing else of a shop that is still closed.
        Assert.Equal(HttpStatusCode.NotFound, (await visitor.SendAsync(HttpMethod.Get, "/api/web-shop/products")).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await visitor.SendAsync(HttpMethod.Post, $"/api/design/drafts/{draft.Id}/link", new { })).Status);
        _shop.Factory.Clock.Skip(TimeSpan.FromMinutes(121));
        Assert.Equal(HttpStatusCode.NotFound, (await OpenAsync(token)).Status);
    }

    /// <summary>During an event, the AI must still see the normal look that it changes, and the event whenever it wants.</summary>
    [Fact]
    public async Task A_link_shows_the_normal_look_or_a_certain_event_whatever_day_it_is()
    {
        var now = _shop.Factory.Clock.GetUtcNow();
        object Event(int from, string accent) => new
        {
            name = "Event", from = now.AddDays(from).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'"), to = now.AddDays(from + 2).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'"), theme = new { accent },
            home = new { title = "Home", blocks = new[] { new { type = "hero", title = $"Event {accent}" } } },
        };
        var draft = (await _shop.PostAsync("/api/configuration/drafts", new { title = "Events", changes = new object[]
        {
            new { section = "theme", key = "theme", value = new { accent = "#111111" } }, new { section = "pages", key = "home", value = Home },
            new { section = "events", key = "today", value = Event(-1, "#222222") }, new { section = "events", key = "later", value = Event(30, "#333333") },
        } })).Read<DraftResponse>();
        var id = Guid.NewGuid();
        await WishAsync(draft.Id, "Please", id);
        await NextAsync(_worker);
        var design = await DesignAsync(id);
        Assert.Equal("Book", design.ProductTypes["book"]);
        async Task<(string, string)> SeeAsync(string address)
        {
            var seen = (await _shop.Factory.CreateBrowser().SendAsync(HttpMethod.Post, "/api/web-shop/shared-draft", new { token = address.Split("#look=")[1] })).Read<OpenedDraftResponse>().Draft;
            return (seen.Front.Theme["accent"]!.ToString(), seen.Pages.Single(p => p.Key == "home").Page["blocks"]![0]!["title"]!.ToString());
        }

        Assert.Equal(("#111111", "Books"), await SeeAsync(design.Look!));
        Assert.Equal(("#222222", "Event #222222"), await SeeAsync(design.EventLooks["today"]));
        Assert.Equal(("#333333", "Event #333333"), await SeeAsync(design.EventLooks["later"]));

        // All of a page is long, so the worker asks for the kinds of blocks that it needs.
        var (names, hero) = ((await _worker.SendAsync(HttpMethod.Get, "/api/work/design/schema?section=pages")).Body, (await _worker.SendAsync(HttpMethod.Get, "/api/work/design/schema?section=pages&blocks=hero")).Body);
        Assert.DoesNotContain("\"poster\"", names);
        Assert.Contains("\"poster\"", hero);
        Assert.True(names.Length < 10_000);
    }

    [Theory]
    [InlineData("http://example.com/a.png")]
    [InlineData("https://localhost/a.png")]
    [InlineData("https://127.0.0.1/a.png")]
    [InlineData("https://169.254.169.254/latest/meta-data")]
    [InlineData("https://10.0.0.5/a.png")]
    [InlineData("https://[::1]/a.png")]
    [InlineData("https://[::ffff:10.0.0.5]/a.png")]
    [InlineData("https://[64:ff9b::a00:5]/a.png")]
    [InlineData("https://user:pass@example.com/a.png")]
    [InlineData("file:///etc/passwd")]
    public async Task A_picture_never_comes_from_the_network_of_the_server(string address)
    {
        var reply = await _worker.SendAsync(HttpMethod.Post, $"/api/work/design/wishes/{await TakeAsync()}/pictures", new { address, description = "A picture" });
        Assert.Equal(HttpStatusCode.BadRequest, reply.Status);
        Assert.Contains("address", reply.Body);
    }

    [Fact]
    public async Task A_worker_adds_a_picture_that_it_made()
    {
        const string dot = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==";
        var added = await _worker.SendAsync(HttpMethod.Post, $"/api/work/design/wishes/{await TakeAsync()}/pictures", new { base64 = dot, description = "A dot" });
        Assert.True(added.Status == HttpStatusCode.OK, added.Body);
        var picture = Assert.Single((await _worker.SendAsync(HttpMethod.Get, "/api/work/design/pictures")).Read<PicturesForDesign>().Pictures);
        Assert.Equal((added.Read<PictureForDesign>().Id, "A dot", 1), (picture.Id, picture.Description, picture.Width));
        Assert.Single(await _shop.GetAsync<List<MediaResponse>>("/api/media"));
        Assert.Equal(HttpStatusCode.BadRequest, (await _worker.SendAsync(HttpMethod.Post, $"/api/work/design/wishes/{await TakeAsync()}/pictures", new { base64 = "PHN2Zz4=", description = "No picture" })).Status);
    }

    [Fact]
    public async Task An_AI_cannot_fill_the_library_or_bring_back_what_a_person_took_away()
    {
        static string Picture(int i) => Convert.ToBase64String([0x47, 0x49, 0x46, 0x38, 0x39, 0x61, 1, 0, 1, 0, 0, (byte)i]);
        var wish = await TakeAsync();
        Task<Reply> AddAsync(Guid id, int i) => _worker.SendAsync(HttpMethod.Post, $"/api/work/design/wishes/{id}/pictures", new { base64 = Picture(i), description = "A picture" });
        Assert.Equal("wish_not_yours", (await AddAsync(Guid.NewGuid(), 0)).ErrorCode);
        for (var i = 0; i < 50; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await AddAsync(wish, i)).Status);
        }

        Assert.Equal("enough_pictures", (await AddAsync(wish, 50)).ErrorCode);
        var id = (await AddAsync(wish, 0)).Read<PictureForDesign>().Id;
        Assert.Equal(HttpStatusCode.OK, (await _shop.PostAsync($"/api/media/{id}/delete", new { })).Status);
        Assert.Equal("picture_taken_away", (await AddAsync(wish, 0)).ErrorCode);
    }

    /// <summary>A draft with "title" and "Title" could be saved, and never opened again.</summary>
    [Fact]
    public async Task Names_that_differ_only_in_capital_letters_are_the_same_name()
    {
        var draft = await DraftAsync();
        var id = Guid.NewGuid();
        await WishAsync(draft.Id, "Please", id);
        await NextAsync(_worker);
        Assert.Equal(HttpStatusCode.BadRequest, (await EditAsync(_worker, id, 1, new { section = "pages", key = "about", value = new { title = "About", blocks = Array.Empty<object>() } },
            new { section = "pages", key = "about", path = "Title", value = "x" })).Status);
        var whole = await _shop.Owner.SendAsync(HttpMethod.Put, $"/api/configuration/drafts/{draft.Id}",
            new { revision = 1, title = "x", changes = new[] { new { section = "pages", key = "home", value = new Dictionary<string, string> { ["title"] = "a", ["Title"] = "b" } } } });
        Assert.Equal(HttpStatusCode.BadRequest, whole.Status);
        Assert.Equal(1, (await _shop.GetAsync<DraftResponse>($"/api/configuration/drafts/{draft.Id}")).Revision);
    }

    [Fact]
    public async Task The_AI_knows_which_page_the_person_means()
    {
        var draft = await DraftAsync();
        var id = Guid.NewGuid();
        Task<Reply> AskAsync(string page, string text = "Shorter") => _shop.PostAsync($"/api/design/drafts/{draft.Id}/wishes", new { id, text, page });
        Assert.Equal(HttpStatusCode.BadRequest, (await AskAsync("../admin")).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await AskAsync("about")).Status);
        Assert.Equal("wish_id_taken", (await AskAsync("about", "Longer")).ErrorCode);
        Assert.Equal("about", (await NextAsync(_worker)).Wish!.Page);
        Assert.Contains("/about#look=", (await DesignAsync(id)).Look);
    }

    /// <summary>A Vietnamese letter is one letter, however it is written down.</summary>
    [Fact]
    public async Task A_long_Vietnamese_page_can_still_be_edited_in_small_steps()
    {
        var text = string.Concat(Enumerable.Repeat("ế", 3_000));
        var page = new { title = "Home", blocks = Enumerable.Range(0, 12).Select(_ => new { type = "text", text }).ToArray() };
        var body = JsonSerializer.Serialize(new { title = "Long", changes = new[] { new { section = "pages", key = "home", value = page } } }, new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
        var made = await _shop.Owner.PostAsync("/api/configuration/drafts", new StringContent(body, System.Text.Encoding.UTF8, "application/json"));
        var draft = JsonSerializer.Deserialize<DraftResponse>(await made.Content.ReadAsStringAsync(), ShopFactory.Json)!;
        var id = Guid.NewGuid();
        await WishAsync(draft.Id, "Please", id);
        await NextAsync(_worker);
        Assert.Equal(HttpStatusCode.OK, (await EditAsync(_worker, id, 1, new { section = "pages", key = "home", path = "title", value = "Start" })).Status);
    }

    private async Task<Guid> TakeAsync()
    {
        await WishAsync((await DraftAsync()).Id, "Please");
        return (await NextAsync(_worker)).Wish!.Id;
    }

    private async Task<DraftResponse> DraftAsync() =>
        (await _shop.PostAsync("/api/configuration/drafts", new { title = "New look", changes = new[] { new { section = "pages", key = "home", value = Home } } })).Read<DraftResponse>();

    private Task<Reply> WishAsync(Guid draftId, string text, Guid? id = null) => _shop.PostAsync($"/api/design/drafts/{draftId}/wishes", new { id = id ?? Guid.NewGuid(), text, page = "home" });

    private static async Task<NextWish> NextAsync(HttpClient worker) => (await worker.SendAsync(HttpMethod.Post, "/api/work/design/next")).Read<NextWish>();

    private async Task<DesignForWish> DesignAsync(Guid wishId) => (await _worker.SendAsync(HttpMethod.Get, $"/api/work/design/wishes/{wishId}")).Read<DesignForWish>();

    private static Task<Reply> EditAsync(HttpClient worker, Guid wishId, int revision, params object[] edits) =>
        worker.SendAsync(HttpMethod.Post, $"/api/work/design/wishes/{wishId}/edits", new { revision, edits });

    private async Task<HttpClient> HireAsync(string name)
    {
        await _shop.Owner.ConfirmAsync();
        var created = await _shop.PostAsync("/api/ai-workers", new { name, job = "Design", daysValid = 7 });
        Assert.True(created.Status == HttpStatusCode.Created, created.Body);
        var client = _shop.Factory.CreateBrowser();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", created.Read<NewWorkerKeyResponse>().Key);
        return client;
    }
}
