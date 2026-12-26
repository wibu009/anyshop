using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain.Results;
using AnyShop.Common.Infrastructure.Outbox;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace AnyShop.Common.Infrastructure.Data;

internal sealed class UnitOfWork(AnyShopDbContext db, IEnumerable<ISaveStep> steps, OutboxNews news, OutboxSignal signal) : IUnitOfWork
{
    public async Task SaveChangesAsync(CancellationToken ct)
    {
        foreach (var step in steps)
        {
            step.Prepare(db);
        }

        try
        {
            await db.SaveChangesAsync(ct);
            if (db.Database.CurrentTransaction is null)
            {
                TellLanes();
            }
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: { } constraint,
        })
        {
            throw new UniqueConstraintException(constraint, e);
        }
    }

    public Task LockAsync(string lockKey, CancellationToken ct) => db.Database.CurrentTransaction is null
        ? throw new InvalidOperationException("A lock needs a transaction.")
        : db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({lockKey}, 0))", ct);

    public async Task<Result<T>> InTransactionAsync<T>(string lockKey, Func<Task<Result<T>>> work, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await LockAsync(lockKey, ct);

        var result = await work();
        if (!result.IsSuccess)
        {
            // Disposing the transaction undoes what was saved so far. Forget the unsaved rest too.
            Forget();
            return result;
        }

        await SaveChangesAsync(ct);
        // Past this point a client that hangs up must not leave the outcome half decided.
        await transaction.CommitAsync(CancellationToken.None);
        TellLanes();
        return result;
    }

    public void Forget()
    {
        db.ChangeTracker.Clear();
        news.Count = 0;
    }

    private void TellLanes()
    {
        if (news.Count > 0)
        {
            signal.Ring(news.Count);
            news.Count = 0;
        }
    }
}
