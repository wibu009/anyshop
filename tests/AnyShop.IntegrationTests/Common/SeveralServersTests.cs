using System.Net;
using System.Net.Http.Json;
using AnyShop.Common.Application.Data;
using AnyShop.IntegrationTests.Abstractions;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.IntegrationTests.Common;

/// <summary>A big shop runs several servers behind one address, and every request can reach another one.</summary>
public sealed class SeveralServersTests : IAsyncLifetime
{
    private TestDatabase _database = null!;
    private ShopFactory[] _servers = [];

    public async ValueTask InitializeAsync()
    {
        _database = await TestDatabase.CreateAsync();
        _servers = [new(_database.ConnectionString), new(_database.ConnectionString), new(_database.ConnectionString)];
        // All of them start at the same moment on a database that is empty.
        await Task.WhenAll(_servers.Select(s => Task.Run(() => s.Services)));
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var server in _servers)
        {
            await server.DisposeAsync();
        }

        await _database.DisposeAsync();
    }

    [Fact]
    public async Task Servers_that_start_together_prepare_the_database_once()
    {
        // Next to it, there is the place for goods between two locations.
        Assert.Equal(1, await CountAsync("locations WHERE seeded_as IS NOT NULL"));
        Assert.Equal(1, await CountAsync("users"));
        Assert.Equal(1, await CountAsync("configuration_versions"));
        Assert.Equal(1, await CountAsync("server_keys"));
        var key = await _database.QueryAsync<string>("SELECT xml FROM server_keys");
        Assert.Contains("ServerKeyDecryptor", key);
        Assert.DoesNotContain("masterKey", key);
    }

    [Fact]
    public async Task A_session_counts_on_every_server()
    {
        var cookie = await SignInAsync(_servers[0]);
        Assert.Equal(HttpStatusCode.OK, await MeAsync(_servers[1], cookie));
        Assert.Equal(HttpStatusCode.OK, await MeAsync(_servers[2], cookie));
    }

    [Fact]
    public async Task A_server_with_another_key_for_secrets_does_not_believe_the_session()
    {
        var cookie = await SignInAsync(_servers[0]);
        await using var stranger = new ShopFactory(_database.ConnectionString) { Settings = { ["Secrets:Key"] = Convert.ToBase64String([.. Enumerable.Repeat((byte)7, 32)]) } };
        Assert.Equal(HttpStatusCode.Unauthorized, await MeAsync(stranger, cookie));
        // It still works, with a key of its own.
        Assert.Equal(HttpStatusCode.OK, await MeAsync(stranger, await SignInAsync(stranger)));
    }

    [Fact]
    public async Task One_server_asks_for_a_passkey_and_another_one_gets_the_answer()
    {
        var device = new SoftwareAuthenticator();
        // One browser with one box of cookies, whichever server answers.
        var cookies = new CookieContainer();
        using (var first = _servers[0].CreateDefaultClient(new Uri("https://localhost"), new CookieContainerHandler(cookies)))
        using (var second = _servers[1].CreateDefaultClient(new Uri("https://localhost"), new CookieContainerHandler(cookies)))
        {
            Assert.True((await first.SignInAsync(ShopFactory.OwnerEmail, ShopFactory.OwnerPassword)).Status < HttpStatusCode.BadRequest);
            var confirmed = await second.ConfirmAsync();
            Assert.True(confirmed.Status < HttpStatusCode.BadRequest, confirmed.Body);
            var (id, options) = await first.StartAsync("/api/auth/passkeys/start");
            var added = await second.SendAsync(HttpMethod.Post, "/api/auth/passkeys", new { challengeId = id, credential = device.Create(options), name = "Phone" });
            Assert.True(added.Status < HttpStatusCode.BadRequest, added.Body);
        }

        using var asked = _servers[1].CreateBrowser();
        using var answered = _servers[2].CreateBrowser();
        var (challenge, question) = await asked.StartAsync("/api/auth/sign-in/passkey/start");
        var answer = new { challengeId = challenge, credential = device.Get(question) };
        // The same answer at the same moment counts once, whichever server gets it.
        var replies = await Task.WhenAll(answered.SendAsync(HttpMethod.Post, "/api/auth/sign-in/passkey/finish", answer), asked.SendAsync(HttpMethod.Post, "/api/auth/sign-in/passkey/finish", answer));
        Assert.Single(replies, r => r.Status < HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task A_limit_counts_the_tries_of_all_servers()
    {
        var notes = _servers.Select(s => s.Services.GetRequiredService<ITemporaryNotes>()).ToArray();
        var tries = await Task.WhenAll(Enumerable.Range(0, 30).Select(i => notes[i % 3].MayTryAsync("test", "somebody", 10, TimeSpan.FromHours(1), CancellationToken.None)));
        Assert.Equal(10, tries.Count(t => t));
        Assert.True(await notes[0].MayTryAsync("test", "somebody else", 10, TimeSpan.FromHours(1), CancellationToken.None));
        Assert.All(_servers, s => s.Clock.Skip(TimeSpan.FromMinutes(61)));
        Assert.True(await notes[1].MayTryAsync("test", "somebody", 10, TimeSpan.FromHours(1), CancellationToken.None));
        // Old notes go away by themselves.
        Assert.Equal(1, await _database.QueryAsync<int>("SELECT count(*)::int FROM temporary_notes WHERE kind = 'test'"));
    }

    [Fact]
    public async Task Only_the_newest_notes_of_somebody_stay()
    {
        var notes = _servers[0].Services.GetRequiredService<ITemporaryNotes>();
        var other = await notes.AddAsync("few", "b", "theirs", TimeSpan.FromMinutes(5), 2, CancellationToken.None);
        var ids = new List<Guid>();
        for (var i = 0; i < 3; i++)
        {
            ids.Add(await notes.AddAsync("few", "a", $"{i}", TimeSpan.FromMinutes(5), 2, CancellationToken.None));
        }

        Assert.Null(await notes.TakeAsync(ids[0], "few", "a", CancellationToken.None));
        Assert.Equal("2", (await notes.TakeAsync(ids[2], "few", "a", CancellationToken.None))!.Text);
        Assert.Null(await notes.TakeAsync(ids[2], "few", "a", CancellationToken.None));
        Assert.Null(await notes.TakeAsync(ids[1], "few", "b", CancellationToken.None));
        Assert.Equal("theirs", (await notes.TakeAsync(other, "few", "b", CancellationToken.None))!.Text);
    }

    [Fact]
    public async Task A_load_balancer_can_ask_whether_a_server_works()
    {
        using var visitor = _servers[0].CreateBrowser();
        var answer = await visitor.GetAsync(new Uri("/api/health", UriKind.Relative), TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        Assert.Equal("Healthy", await answer.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        foreach (var method in new[] { HttpMethod.Head, HttpMethod.Options })
        {
            using var request = new HttpRequestMessage(method, "/api/health");
            Assert.Equal(HttpStatusCode.OK, (await visitor.SendAsync(request, TestContext.Current.CancellationToken)).StatusCode);
        }
    }

    /// <summary>Requests that hold a connection and need a second one would all wait for each other.</summary>
    [Fact]
    public async Task Many_requests_with_few_connections_do_not_stop_the_server()
    {
        await using var small = new ShopFactory(new Npgsql.NpgsqlConnectionStringBuilder(_database.ConnectionString) { MaxPoolSize = 4 }.ConnectionString);
        using var visitor = small.CreateBrowser();
        await visitor.GetAsync(new Uri("/api/health", UriKind.Relative), TestContext.Current.CancellationToken);
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var replies = await Task.WhenAll(Enumerable.Range(0, 12).Select(i => visitor.SendAsync(HttpMethod.Post, "/api/web-shop/orders/find",
            new { number = "W-000001", phone = $"09012345{i:00}", trackingToken = WebShopClient.NewToken() })));
        Assert.All(replies, r => Assert.True(r.Status < HttpStatusCode.InternalServerError, r.Body));
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(10), $"It took {watch.Elapsed}.");
    }

    [Theory]
    [InlineData("10.0.0.9, 10.1.0.0/16", 1, 1)]
    [InlineData("", 0, 0)]
    public void The_proxies_can_be_one_text(string proxies, int addresses, int networks)
    {
        using var server = new ShopFactory(_database.ConnectionString) { Settings = { ["Shop:TrustedProxies"] = proxies } };
        var options = server.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<Microsoft.AspNetCore.Builder.ForwardedHeadersOptions>>().Value;
        Assert.Equal((addresses, networks), (options.KnownProxies.Count, options.KnownIPNetworks.Count));
    }

    private Task<int> CountAsync(string table) => _database.QueryAsync<int>($"SELECT count(*)::int FROM {table}");

    private static async Task<string> SignInAsync(ShopFactory server)
    {
        using var client = server.CreateBrowser();
        var answer = await client.PostAsJsonAsync("/api/auth/sign-in", new { email = ShopFactory.OwnerEmail, password = ShopFactory.OwnerPassword });
        answer.EnsureSuccessStatusCode();
        return answer.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("anyshop=", StringComparison.Ordinal)).Split(';')[0];
    }

    private static HttpClient Browser(ShopFactory server, string cookie)
    {
        var client = server.CreateClient(new() { BaseAddress = new Uri("https://localhost"), HandleCookies = false });
        client.DefaultRequestHeaders.Add("Cookie", cookie);
        return client;
    }

    private static async Task<HttpStatusCode> MeAsync(ShopFactory server, string cookie)
    {
        using var client = Browser(server, cookie);
        return (await client.GetAsync(new Uri("/api/auth/me", UriKind.Relative))).StatusCode;
    }
}
