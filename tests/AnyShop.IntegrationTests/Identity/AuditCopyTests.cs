using System.Net;
using System.Text.Json.Nodes;
using AnyShop.IntegrationTests.Abstractions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using AnyShop.Modules.Identity.Application.Security;

namespace AnyShop.IntegrationTests.Identity;

/// <summary>The copy of the audit log outside, and what every answer tells the browser.</summary>
public sealed class AuditCopyTests : IAsyncLifetime
{
    private readonly List<(string? Key, string Shop, string[] Lines)> _received = [];
    private int _status = 204;
    private bool _hasFollowed;
    private WebApplication _storage = null!;

    public async ValueTask InitializeAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        _storage = builder.Build();
        _storage.MapPost("/log", async (HttpContext context) =>
        {
            using var reader = new StreamReader(context.Request.Body);
            _received.Add((context.Request.Headers.Authorization, context.Request.Headers["X-Shop"]!, (await reader.ReadToEndAsync()).TrimEnd('\n').Split('\n')));
            context.Response.StatusCode = _status;
            context.Response.Headers.Location = "/elsewhere";
        });
        _storage.MapPost("/elsewhere", () =>
        {
            _hasFollowed = true;
        });
        _storage.MapGet("/elsewhere", () =>
        {
            _hasFollowed = true;
        });
        await _storage.StartAsync();
    }

    public async ValueTask DisposeAsync() => await _storage.DisposeAsync();

    [Fact]
    public async Task Every_entry_arrives_outside_in_order_and_nothing_is_lost()
    {
        await using var shop = await StartAsync();
        await shop.Owner.ConfirmAsync();
        await shop.Owner.AddPasskeyAsync(new SoftwareAuthenticator());
        await shop.Owner.SetRefundLimitAsync(5);
        // Other work may still be on its way to the database with a lower number.
        await CopyAsync(shop);
        Assert.Empty(_received);

        shop.Factory.Clock.Skip(TimeSpan.FromMinutes(2));
        foreach (var refusal in new[] { 500, 401, 302 })
        {
            _status = refusal;
            await CopyAsync(shop);
        }

        // The key must not travel to where somebody else points.
        Assert.False(_hasFollowed);
        Assert.NotNull((await shop.Owner.GetSecurityAsync()).AuditCopy!.FailingSince);
        await shop.RunWorkerAsync();
        Assert.DoesNotContain(shop.Factory.Mailbox.Mails, m => m.Subject.Contains("audit log"));
        shop.Factory.Clock.Skip(TimeSpan.FromHours(1));
        await CopyAsync(shop);
        await CopyAsync(shop);
        await shop.RunWorkerAsync();
        Assert.Single(shop.Factory.Mailbox.Mails, m => m.Subject.Contains("audit log"));

        _status = 204;
        _received.Clear();
        await CopyAsync(shop);
        var (key, name, lines) = Assert.Single(_received);
        Assert.Equal(("Bearer write-only", "localhost"), (key, name));
        var entries = lines.Select(l => JsonNode.Parse(l)!).ToList();
        Assert.Equal(await shop.CountAsync("audit_entries"), entries.Count);
        Assert.Equal(entries.Select(e => e["id"]!.GetValue<long>()).Order(), entries.Select(e => e["id"]!.GetValue<long>()));
        Assert.Contains(entries, e => e["action"]!.GetValue<string>() == "security.changed" && e["summary"]!.GetValue<string>().Contains("5 VND"));

        await CopyAsync(shop);
        Assert.Single(_received);
        Assert.True((await shop.Owner.GetSecurityAsync()).AuditCopy is { FailingSince: null, SentAt: not null, Host: "127.0.0.1" });
    }

    [Fact]
    public async Task A_long_log_goes_out_in_parts()
    {
        await using var shop = await StartAsync();
        await shop.Database.ExecuteAsync(
            """
            INSERT INTO audit_entries (created_at, actor_type, actor_id, action, subject_type, subject_id, summary)
            SELECT now() - interval '1 day', 'System', gen_random_uuid(), 'test', 'Test', n::text, 'Entry ' || n FROM generate_series(1, 1200) n
            """);
        shop.Factory.Clock.Skip(TimeSpan.FromMinutes(2));
        await CopyAsync(shop);
        Assert.Equal([500, 500], _received.Take(2).Select(r => r.Lines.Length));
        Assert.Equal(await shop.CountAsync("audit_entries"), _received.SelectMany(r => r.Lines).Distinct().Count());
    }

    [Theory]
    [InlineData("http://logs.example.test/add")]
    [InlineData("logs.example.test")]
    public async Task The_log_never_travels_in_the_open(string address)
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var factory = new ShopFactory(database.ConnectionString) { Settings = new() { ["Audit:SendTo"] = address } };
        Assert.Contains("Audit:SendTo", Assert.ThrowsAny<Exception>(factory.CreateBrowser).ToString());
    }

    [Fact]
    public async Task Browsers_store_and_guess_nothing()
    {
        await using var shop = await Shop.StartAsync();
        foreach (var path in new[] { "/api/orders", "/api/web-shop/front", "/api/nothing-here", "/api/orders/not-a-number" })
        {
            var answer = await shop.Owner.GetAsync(new Uri(path, UriKind.Relative), TestContext.Current.CancellationToken);
            Assert.Equal("no-store", answer.Headers.GetValues("Cache-Control").Single());
            Assert.Equal("nosniff", answer.Headers.GetValues("X-Content-Type-Options").Single());
            Assert.Contains("frame-ancestors 'none'", answer.Headers.GetValues("Content-Security-Policy").Single());
        }
    }

    private Task<Shop> StartAsync() => Shop.StartAsync(new() { ["Audit:SendTo"] = $"{_storage.Urls.Single()}/log", ["Audit:Key"] = "write-only" });

    private static async Task CopyAsync(Shop shop)
    {
        for (var hasMore = true; hasMore;)
        {
            await using var scope = shop.Factory.Services.CreateAsyncScope();
            hasMore = await scope.ServiceProvider.GetRequiredService<ISecurityWorker>().CopyAuditLogAsync(CancellationToken.None);
        }
    }
}
