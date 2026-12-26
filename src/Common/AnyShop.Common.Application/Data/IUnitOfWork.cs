using AnyShop.Common.Domain.Results;

namespace AnyShop.Common.Application.Data;

/// <summary>Saves what the repositories changed.</summary>
public interface IUnitOfWork
{
    /// <exception cref="UniqueConstraintException">Another record already uses a value that must be unique.</exception>
    Task SaveChangesAsync(CancellationToken ct);

    /// <summary>
    /// Runs the work in one transaction and commits it if it succeeds. A refused result or an exception saves
    /// nothing. Work with the same key takes turns. Most commands use <c>ITransactionalCommand</c> instead.
    /// </summary>
    Task<Result<T>> InTransactionAsync<T>(string lockKey, Func<Task<Result<T>>> work, CancellationToken ct);

    /// <summary>For work that does one thing after the other. What was loaded or not saved before does not count any more.</summary>
    void Forget();

    /// <summary>Makes work with the same key take turns until the current transaction ends.</summary>
    Task LockAsync(string lockKey, CancellationToken ct);
}
