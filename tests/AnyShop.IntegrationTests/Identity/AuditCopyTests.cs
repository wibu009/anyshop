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
        await CopyAsync(shop);
        Assert.Equal([500, 500], _received.Take(2).Select(r => r.Lines.Length));
        Assert.Equal(await shop.CountAsync("audit_entries"), _received.SelectMany(r => r.Lines).Distinct().Count());
    }

    /// <summary>An entry has its number before it is saved, so a lower number can come last, however long that takes.</summary>
    [Fact]
    public async Task An_entry_that_is_saved_late_is_not_forgotten()
    {
        await using var shop = await StartAsync();
        await CopyAsync(shop);
        _received.Clear();
        const string Insert = "INSERT INTO audit_entries (created_at, actor_type, actor_id, action, subject_type, subject_id, summary) VALUES (now(), 'System', gen_random_uuid(), 'test', 'Test', '1', '{0}')";
        await using var connection = new Npgsql.NpgsqlConnection(shop.Database.ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using (var transaction = await connection.BeginTransactionAsync(TestContext.Current.CancellationToken))
        {
            await using var slow = new Npgsql.NpgsqlCommand(string.Format(System.Globalization.CultureInfo.InvariantCulture, Insert, "slow"), connection, transaction);
            await slow.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
            await shop.Database.ExecuteAsync(string.Format(System.Globalization.CultureInfo.InvariantCulture, Insert, "quick"));
            shop.Factory.Clock.Skip(TimeSpan.FromHours(1));
            await CopyAsync(shop, waits: false);
            Assert.Empty(_received);
            await transaction.CommitAsync(TestContext.Current.CancellationToken);
        }

        await CopyAsync(shop);
        Assert.Equal(["slow", "quick"], _received.SelectMany(r => r.Lines).Select(l => JsonNode.Parse(l)!["summary"]!.GetValue<string>()));
    }

    [Fact]
    public async Task Large_entries_never_block_the_ones_behind_them()
    {
        await using var shop = await StartAsync();
        await shop.Database.ExecuteAsync(
            """
            INSERT INTO audit_entries (created_at, actor_type, actor_id, action, subject_type, subject_id, summary, after)
            SELECT now(), 'System', gen_random_uuid(), 'test', 'Test', n::text, 'Large', to_jsonb(repeat('ă', CASE n WHEN 3 THEN 600000 ELSE 200000 END)) FROM generate_series(1, 5) n
            """);
        await CopyAsync(shop);
        Assert.All(_received, r => Assert.True(r.Lines.Sum(l => System.Text.Encoding.UTF8.GetByteCount(l) + 1) <= 1_000_000));
        var large = _received.SelectMany(r => r.Lines).Select(l => JsonNode.Parse(l)!).Where(e => e["summary"]!.GetValue<string>() == "Large").ToList();
        Assert.Equal([false, false, true, false, false], large.Select(e => e["valuesLeftOut"]!.GetValue<bool>()));
        Assert.Equal(200_000, large[0]["after"]!.GetValue<string>().Length);
    }

    [Fact]
    public async Task Another_storage_gets_the_whole_log()
    {
        await using var shop = await StartAsync();
        await CopyAsync(shop);
        var all = _received.Sum(r => r.Lines.Length);
        _received.Clear();
        await using var moved = new ShopFactory(shop.Database.ConnectionString) { Settings = new() { ["Audit:SendTo"] = $"{_storage.Urls.Single()}/log?new" } };
        await CopyAsync(moved, shop.Database);
        Assert.Equal(all, _received.Sum(r => r.Lines.Length));
    }

    [Fact]
    public async Task A_key_that_cannot_be_sent_is_refused_at_the_start()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var factory = new ShopFactory(database.ConnectionString) { Settings = new() { ["Audit:SendTo"] = "https://logs.example.test", ["Audit:Key"] = "a\nb" } };
        Assert.Contains("Audit:Key", Assert.ThrowsAny<Exception>(factory.CreateBrowser).ToString());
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

    private static Task CopyAsync(Shop shop, bool waits = true) => CopyAsync(shop.Factory, shop.Database, waits);

    /// <param name="waits">
    /// Tests of other classes use the same database server at the same moment, and the copy waits until their transactions are over too.
    /// </param>
    private static async Task CopyAsync(ShopFactory factory, TestDatabase database, bool waits = true)
    {
        await SendAsync();
        if (!waits)
        {
            return;
        }

        var deadline = DateTime.UtcNow.AddMinutes(1);
        while (await database.QueryAsync<long>("SELECT count(*) FROM audit_copy WHERE next_after > pg_snapshot_xmin(pg_current_snapshot())::text::bigint") > 0)
        {
            Assert.True(DateTime.UtcNow < deadline, "The other transactions did not end in a minute.");
            await Task.Delay(50, TestContext.Current.CancellationToken);
        }

        await SendAsync();

        async Task SendAsync()
        {
            for (var hasMore = true; hasMore;)
            {
                await using var scope = factory.Services.CreateAsyncScope();
                hasMore = await scope.ServiceProvider.GetRequiredService<ISecurityWorker>().CopyAuditLogAsync(CancellationToken.None);
            }
        }
    }
}
