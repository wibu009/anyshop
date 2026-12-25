namespace AnyShop.Modules.Identity.Domain.Auditing;

public interface IAuditCopyRepository
{
    /// <summary>Makes the row if it is the first time.</summary>
    Task<AuditCopy> GetAsync(CancellationToken ct);

    /// <returns>The newest entry, and the first transaction that begins after this moment.</returns>
    Task<(long EntryId, long Transaction)> LookAsync(CancellationToken ct);

    /// <summary>Whether every transaction before this one has ended, so nothing of it can still show up.</summary>
    Task<bool> AreOverBeforeAsync(long transaction, CancellationToken ct);
}
