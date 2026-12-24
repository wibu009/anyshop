namespace AnyShop.Common.Application.Outbox;

/// <summary>
/// Does one kind of work from the outbox. It runs outside any transaction and at least once, so doing it again must be
/// safe.
/// </summary>
public interface IOutboxHandler
{
    string Kind { get; }

    /// <param name="attempt">1 for the first time.</param>
    /// <returns>Null if the work is finished, or how long to wait before the next attempt.</returns>
    Task<TimeSpan?> HandleAsync(Guid subjectId, int attempt, CancellationToken ct);
}
