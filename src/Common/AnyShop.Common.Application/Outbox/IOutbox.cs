namespace AnyShop.Common.Application.Outbox;

/// <summary>
/// Work outside the database that must happen after the current transaction, such as a call to a payment gateway. It
/// is saved together with the business change, so it can neither be forgotten nor start for a change that was undone.
/// </summary>
public interface IOutbox
{
    /// <param name="kind">Which <see cref="IOutboxHandler"/> does it.</param>
    /// <param name="subjectId">What it is about. The details stay in the table of the module.</param>
    void Add(string kind, Guid subjectId, DateTimeOffset? notBefore = null);

    /// <summary>Does work that is already waiting for its next attempt now, because there is news. Nothing if it is finished.</summary>
    Task WakeAsync(string kind, Guid subjectId, CancellationToken ct);
}
