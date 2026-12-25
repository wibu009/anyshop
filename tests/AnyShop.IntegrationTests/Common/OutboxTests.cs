using System.Collections.Concurrent;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Outbox;
using AnyShop.Common.Domain.Results;
using AnyShop.Common.Infrastructure.Outbox;
using AnyShop.IntegrationTests.Abstractions;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.IntegrationTests.Common;

/// <summary>Work that happens after a transaction, with the real lanes of a server.</summary>
public sealed class OutboxTests : IAsyncLifetime
{
    private readonly Recorder _recorder = new();
    private Shop _shop = null!;

    public async ValueTask InitializeAsync() => _shop = await Shop.StartAsync();

    public ValueTask DisposeAsync() => _shop.DisposeAsync();

    [Fact]
    public async Task New_work_begins_at_once_and_only_if_it_was_saved()
    {
        await using var app = Start(new OutboxOptions(Lanes: 4, Pause: TimeSpan.FromHours(1)), runs: true);
        // The lanes have looked by the time that this is done, and would not look again for an hour.
        await AddAsync(app, isSaved: true, Guid.NewGuid());
        await _recorder.WaitForAsync(1);
        await Task.Delay(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);
        var (saved, undone) = (Guid.NewGuid(), Guid.NewGuid());
        await AddAsync(app, isSaved: false, undone);
        await AddAsync(app, isSaved: true, saved);
        await _recorder.WaitForAsync(2);
        // Many at once keep all lanes busy until nothing is left.
        await AddAsync(app, isSaved: true, [.. Enumerable.Range(0, 200).Select(_ => Guid.NewGuid())]);
        await _recorder.WaitForAsync(202);
        Assert.Contains(saved, _recorder.Done);
        Assert.DoesNotContain(undone, _recorder.Done);
        Assert.Equal(202, _recorder.Done.Distinct().Count());
        Assert.True(_recorder.MostAtOnce > 1);
    }

    [Fact]
    public async Task Work_behind_a_closed_gate_waits_without_a_try_and_all_other_work_goes_on()
    {
        await using var app = Start(OutboxOptions.Default, runs: false);
        var (first, second) = (Guid.NewGuid(), Guid.NewGuid());
        await _shop.Database.ExecuteAsync($"INSERT INTO outbox_messages (id, kind, subject_id, created_at, attempts, next_attempt_at) VALUES (gen_random_uuid(), 'gated', '{first}', now(), 0, now() - interval '1 year'), (gen_random_uuid(), 'open', '{second}', now(), 0, now() - interval '1 month')");
        _recorder.IsOpen = false;
        await RunAsync(app);
        Assert.Equal([second], _recorder.Done);
        Assert.Equal(1, await _shop.CountAsync("outbox_messages", "kind = 'gated' AND attempts = 0"));
        _recorder.IsOpen = true;
        await RunAsync(app);
        Assert.Equal([second, first], _recorder.Done);
    }

    [Fact]
    public async Task Finished_work_goes_after_a_month_and_open_work_never()
    {
        var now = _shop.Factory.Clock.GetUtcNow();
        async Task AddOldAsync(string kind, int count, int createdDaysAgo, int? doneDaysAgo)
        {
            for (var i = 0; i < count; i++)
            {
                var (created, done) = (now.AddDays(-createdDaysAgo), doneDaysAgo is { } days ? $"'{now.AddDays(-days):O}'" : "NULL");
                await _shop.Database.ExecuteAsync($"INSERT INTO outbox_messages (id, kind, subject_id, created_at, attempts, next_attempt_at, done_at) VALUES ('{Guid.CreateVersion7(created)}', '{kind}', gen_random_uuid(), '{created:O}', 1, '{created:O}', {done})");
            }
        }

        await AddOldAsync("old", 3, createdDaysAgo: 40, doneDaysAgo: 31);
        await AddOldAsync("fresh", 2, createdDaysAgo: 40, doneDaysAgo: 29);
        await AddOldAsync("open", 1, createdDaysAgo: 400, doneDaysAgo: null);
        await using var scope = _shop.Factory.Services.CreateAsyncScope();
        Assert.False(await scope.ServiceProvider.GetRequiredService<IOutboxProcessor>().CleanAsync(TestContext.Current.CancellationToken));
        Assert.Equal((0, 2, 1), (await _shop.CountAsync("outbox_messages", "kind = 'old'"), await _shop.CountAsync("outbox_messages", "kind = 'fresh'"), await _shop.CountAsync("outbox_messages", "kind = 'open'")));
    }

    private Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> Start(OutboxOptions options, bool runs)
    {
        var app = _shop.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.AddSingleton(options);
            services.AddScoped<IOutboxHandler>(_ => new Work("open", _recorder)).AddScoped<IOutboxHandler>(_ => new Work("gated", _recorder)).AddSingleton<IOutboxGate>(_recorder);
            if (runs)
            {
                services.AddHostedService<OutboxWorker>();
            }
        }));
        _ = app.Server;
        return app;
    }

    private static async Task AddAsync(Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> app, bool isSaved, params Guid[] subjects)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var (outbox, unitOfWork) = (scope.ServiceProvider.GetRequiredService<IOutbox>(), scope.ServiceProvider.GetRequiredService<IUnitOfWork>());
        await unitOfWork.InTransactionAsync<bool>("test", async () =>
        {
            foreach (var subject in subjects)
            {
                outbox.Add("open", subject);
            }

            await unitOfWork.SaveChangesAsync(CancellationToken.None);
            // Nobody may see it before it is committed.
            await Task.Delay(100);
            return isSaved ? true : Error.Conflict("undone", "Undone.");
        }, CancellationToken.None);
    }

    private static async Task RunAsync(Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> app)
    {
        for (var hasMore = true; hasMore;)
        {
            await using var scope = app.Services.CreateAsyncScope();
            hasMore = await scope.ServiceProvider.GetRequiredService<IOutboxProcessor>().ProcessNextAsync(CancellationToken.None);
        }
    }

    private sealed class Recorder : IOutboxGate
    {
        private int _now;

        public ConcurrentQueue<Guid> Done { get; } = [];
        public int MostAtOnce { get; private set; }
        public string Kind => "gated";
        public bool IsOpen { get; set; } = true;

        public async Task RecordAsync(Guid subject)
        {
            MostAtOnce = Math.Max(MostAtOnce, Interlocked.Increment(ref _now));
            await Task.Delay(5);
            Interlocked.Decrement(ref _now);
            Done.Enqueue(subject);
        }

        public async Task WaitForAsync(int count)
        {
            for (var i = 0; i < 400 && Done.Count < count; i++)
            {
                await Task.Delay(25);
            }

            Assert.Equal(count, Done.Count);
        }
    }

    private sealed class Work(string kind, Recorder recorder) : IOutboxHandler
    {
        public string Kind => kind;

        public async Task<TimeSpan?> HandleAsync(Guid subjectId, int attempt, CancellationToken ct)
        {
            await recorder.RecordAsync(subjectId);
            return null;
        }
    }
}
