using AnyShop.Common.Application.Outbox;
using AnyShop.Common.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace AnyShop.Common.Infrastructure.Outbox;

internal sealed class Outbox(AnyShopDbContext db, TimeProvider clock) : IOutbox
{
    public void Add(string kind, Guid subjectId, DateTimeOffset? notBefore = null) =>
        db.Add(new OutboxMessage
        {
            Id = Guid.CreateVersion7(), Kind = kind, SubjectId = subjectId, CreatedAt = clock.GetUtcNow(), NextAttemptAt = notBefore ?? clock.GetUtcNow(),
        });

    public Task WakeAsync(string kind, Guid subjectId, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        return db.Set<OutboxMessage>().Where(m => m.Kind == kind && m.SubjectId == subjectId && m.DoneAt == null && m.NextAttemptAt > now)
            .ExecuteUpdateAsync(update => update.SetProperty(m => m.NextAttemptAt, now).SetProperty(m => m.Attempts, 0), ct);
    }
}

/// <summary>
/// Several servers may work at the same time: whoever takes a message moves its next attempt into the future, and
/// nobody else sees it until then. If a server dies on the way, another one repeats the work after that time.
/// </summary>
internal sealed partial class OutboxProcessor(AnyShopDbContext db, IServiceScopeFactory scopes, TimeProvider clock, ILogger<OutboxProcessor> logger) : IOutboxProcessor
{
    /// <summary>Longer than any handler may take.</summary>
    private static readonly TimeSpan Lease = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan LongestPause = TimeSpan.FromHours(1);

    public async Task<bool> ProcessNextAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var taken = await db.Set<OutboxMessage>().FromSql(
            $"""
            UPDATE outbox_messages SET attempts = attempts + 1, next_attempt_at = {now + Lease}
            WHERE id = (SELECT id FROM outbox_messages WHERE done_at IS NULL AND next_attempt_at <= {now}
                        ORDER BY next_attempt_at, id LIMIT 1 FOR UPDATE SKIP LOCKED)
            RETURNING *
            """).AsNoTracking().ToListAsync(ct);
        if (taken is not [var message])
        {
            return false;
        }

        TimeSpan? pause;
        string? error = null;
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var handler = scope.ServiceProvider.GetServices<IOutboxHandler>().Single(h => h.Kind == message.Kind);
            pause = await handler.HandleAsync(message.SubjectId, message.Attempts, ct);
        }
        catch (Exception e) when (e is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            LogFailed(e, message.Kind, message.SubjectId, message.Attempts);
            (pause, error) = (PauseAfter(message.Attempts), e.GetType().Name);
        }

        var finished = clock.GetUtcNow();
        // If somebody woke it up in the meantime, there is news that this attempt may have missed. Then it runs again.
        await db.Set<OutboxMessage>().Where(m => m.Id == message.Id && m.NextAttemptAt == message.NextAttemptAt).ExecuteUpdateAsync(update => update
            .SetProperty(m => m.DoneAt, pause == null ? finished : null)
            .SetProperty(m => m.NextAttemptAt, finished + (pause ?? TimeSpan.Zero))
            .SetProperty(m => m.LastError, error), ct);
        return true;
    }

    /// <summary>10 seconds, 20, 40, and so on, but at most an hour.</summary>
    private static TimeSpan PauseAfter(int attempts) =>
        TimeSpan.FromSeconds(Math.Min(LongestPause.TotalSeconds, 10 * Math.Pow(2, Math.Min(attempts, 20) - 1)));

    [LoggerMessage(LogLevel.Error, "Work of the kind {Kind} about {SubjectId} failed at attempt {Attempt} and will be repeated")]
    private partial void LogFailed(Exception e, string kind, Guid subjectId, int attempt);
}
