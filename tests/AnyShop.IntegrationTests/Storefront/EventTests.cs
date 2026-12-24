using System.Net;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Storefront.Application.Front;

namespace AnyShop.IntegrationTests.Storefront;

/// <summary>The shop changes its clothes by itself, and changes back (docs/CUSTOMIZATION.md).</summary>
public sealed class EventTests : IAsyncLifetime
{
    private readonly object _normalHome = new { title = "Start", blocks = new object[] { new { type = "hero", title = "Every day" } } };
    private Shop _shop = null!;
    private HttpClient _visitor = null!;
    private DateTimeOffset _now;

    public async ValueTask InitializeAsync()
    {
        _shop = await Shop.StartAsync();
        await _shop.OpenWebShopAsync(withBankAccount: false);
        _visitor = _shop.Factory.CreateBrowser();
        var now = _shop.Factory.Clock.GetUtcNow();
        _now = new DateTimeOffset(now.Year, now.Month, now.Day, now.Hour, now.Minute, 0, TimeSpan.Zero);
    }

    public ValueTask DisposeAsync() => _shop.DisposeAsync();

    [Fact]
    public async Task An_event_starts_and_ends_without_anybody()
    {
        await PublishAsync(new Change("theme", "theme", new { accent = "#123456", radius = 4 }), new Change("pages", "home", _normalHome),
            new Change("events", "new-year", Event(_now.AddDays(7), _now.AddDays(10), new { accent = "#aa0000", falling = "apricot" }, "Happy new year")));
        var before = await FrontAsync();
        // Nobody learns months before when something will happen.
        Assert.Equal(("#123456", null, null, "Every day"), (before.Theme["accent"]!.ToString(), before.EventEndsAt, before.ChangesAt, await TitleAsync()));

        await SkipToAsync(_now.AddDays(7).AddMinutes(-2));
        Assert.Equal(("#123456", _now.AddDays(7)), ((await FrontAsync()).Theme["accent"]!.ToString(), (await FrontAsync()).ChangesAt));
        await SkipToAsync(_now.AddDays(7).AddSeconds(1));
        var during = await FrontAsync();
        // What the event does not say stays like every day.
        Assert.Equal(("#aa0000", "apricot", 4, _now.AddDays(10), null, "Happy new year"), (during.Theme["accent"]!.ToString(), during.Theme["falling"]!.ToString(),
            during.Theme["radius"]!.GetValue<int>(), during.EventEndsAt, during.ChangesAt, await TitleAsync()));

        await SkipToAsync(_now.AddDays(10).AddSeconds(1));
        var after = await FrontAsync();
        Assert.Equal(("#123456", "none", null, null, "Every day"),
            (after.Theme["accent"]!.ToString(), after.Theme["falling"]!.ToString(), after.EventEndsAt, after.ChangesAt, await TitleAsync()));
    }

    [Fact]
    public async Task Rolling_back_also_ends_an_event()
    {
        await PublishAsync(new Change("pages", "home", _normalHome));
        var version = (int)await _shop.CountAsync("configuration_versions", "true");
        await PublishAsync(new Change("events", "sale", Event(_now.AddHours(-1), _now.AddDays(1), new { accent = "#aa0000" }, "Sale")));
        Assert.Equal("Sale", await TitleAsync());
        await _shop.Owner.RollBackAsync(toVersion: version, currentVersion: version + 1);
        Assert.Equal(("Every day", null), (await TitleAsync(), (await FrontAsync()).EventEndsAt));
    }

    [Fact]
    public async Task What_cannot_happen_is_a_problem_in_the_draft()
    {
        var longOne = Event(_now, _now.AddDays(10));
        await ProblemAsync("Only one event can happen at a time", new Change("events", "long", longOne), new Change("events", "short", Event(_now.AddDays(1), _now.AddDays(2))),
            new Change("events", "last", Event(_now.AddDays(9), _now.AddDays(11))));
        await ProblemAsync("must end after it starts", new Change("events", "a", Event(_now, _now)));
        await ProblemAsync("needs a first and a last moment", new Change("events", "a", new { name = "A" }));
        await ProblemAsync("needs a name", new Change("events", "a", new { from = Text(_now), to = Text(_now.AddDays(1)) }));
        await ProblemAsync("a moment in UTC", new Change("events", "a", new { name = "A", from = "2027-02-30T00:00:00Z", to = "tomorrow" }));
        await ProblemAsync("a color such as", new Change("events", "a", Event(_now, _now.AddDays(1), new { accent = "red" })));
        await ProblemAsync("Leads to", new Change("events", "a",
            new { name = "A", from = Text(_now), to = Text(_now.AddDays(1)), home = new { title = "x", blocks = new object[] { new { type = "hero", link = "javascript:alert(1)" } } } }));
        await ProblemAsync("not in the media library", new Change("events", "a", Event(_now, _now.AddDays(1), new { logo = Guid.NewGuid() })));

        // One can start in the very moment when another one ends.
        var good = await _shop.Owner.CreateDraftAsync(new Change("events", "a", Event(_now, _now.AddDays(1), new { text = "#eeeeee", page = "#ffffff" })),
            new Change("events", "b", Event(_now.AddDays(1), _now.AddDays(2))));
        Assert.Empty(good.Problems);
        // The person who approves it sees the time of the shop, and what nobody could read.
        Assert.Contains(good.Preview.SelectMany(d => d.Lines), l => l.Label == "Starts" && l.After!.Contains("(Asia/Ho_Chi_Minh)"));
        Assert.Contains(good.Preview.SelectMany(d => d.Warnings), w => w.Contains("hard to read"));
        var empty = await _shop.Owner.CreateDraftAsync(new Change("events", "a", new { name = "A", from = Text(_now), to = Text(_now.AddDays(1)), home = new { title = "Start", description = "Read me", blocks = Array.Empty<object>() } }));
        Assert.Contains(empty.Preview.SelectMany(d => d.Lines), l => l.After == "Read me");
        Assert.Contains(empty.Preview.SelectMany(d => d.Warnings), w => w.Contains("start page of this event is empty"));
    }

    private static string Text(DateTimeOffset moment) => moment.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'");

    private static object Event(DateTimeOffset from, DateTimeOffset to, object? theme = null, string? title = null) => title is null
        ? new { name = "An event", from = Text(from), to = Text(to), theme = theme ?? new { } }
        : new { name = "An event", from = Text(from), to = Text(to), theme = theme ?? new { }, home = new { title = "Start", blocks = new object[] { new { type = "hero", title } } } };

    private async Task PublishAsync(params Change[] changes)
    {
        var draft = await _shop.Owner.CreateDraftAsync(changes);
        Assert.Empty(draft.Problems);
        foreach (var action in new[] { "approve", "publish" })
        {
            Assert.Equal(HttpStatusCode.OK, (await _shop.Owner.DraftActionAsync(draft, action)).Status);
        }
    }

    private async Task ProblemAsync(string message, params Change[] changes)
    {
        var draft = await _shop.Owner.CreateDraftAsync(changes);
        Assert.Contains(draft.Problems, p => p.Message.Contains(message));
        Assert.Equal(HttpStatusCode.OK, (await _shop.Owner.SendAsync(HttpMethod.Get, $"/api/design/drafts/{draft.Id}")).Status);
        await _shop.Owner.DraftActionAsync(draft, "discard");
    }

    private Task SkipToAsync(DateTimeOffset moment)
    {
        _shop.Factory.Clock.Skip(moment - _shop.Factory.Clock.GetUtcNow());
        return Task.CompletedTask;
    }

    private async Task<FrontResponse> FrontAsync() => (await _visitor.SendAsync(HttpMethod.Get, "/api/web-shop")).Read<FrontResponse>();

    private async Task<string> TitleAsync() =>
        (await _visitor.SendAsync(HttpMethod.Get, "/api/web-shop/pages/home")).Read<FrontPageResponse>().Page["blocks"]![0]!["title"]!.ToString();
}
