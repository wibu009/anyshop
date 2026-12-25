namespace AnyShop.Modules.Identity.Domain.Auditing;

/// <summary>How far the audit log has reached the storage outside. There is one row.</summary>
public sealed class AuditCopy
{
    public const int OnlyId = 1;

    /// <summary>A short break of the other side is no reason for a message.</summary>
    public static readonly TimeSpan Patience = TimeSpan.FromHours(1);

    private AuditCopy()
    {
    }

    public int Id { get; private set; }

    /// <summary>The hash of the address. Another storage begins with the first entry again.</summary>
    public string StorageHash { get; private set; } = "";

    /// <summary>All entries up to this one have arrived.</summary>
    public long LastEntryId { get; private set; }

    /// <summary>
    /// How far the log can go out next. An entry gets its number before its transaction ends, so a lower number can show
    /// up after a higher one. Up to here, nothing can show up any more once <see cref="NextAfter"/> is over.
    /// </summary>
    public long? NextEntryId { get; private set; }

    /// <summary>The first transaction that began after somebody looked. All before it have to be over.</summary>
    public long? NextAfter { get; private set; }
    public DateTimeOffset? SentAt { get; private set; }

    /// <summary>Since when nothing arrives any more. Empty while it works.</summary>
    public DateTimeOffset? FailingSince { get; private set; }
    public bool WasReported { get; private set; }

    public static AuditCopy Begin() => new() { Id = OnlyId };

    /// <summary>Begins from the first entry if it is another storage than before.</summary>
    public void GoTo(string storageHash)
    {
        if (StorageHash != storageHash)
        {
            (StorageHash, LastEntryId, NextEntryId, NextAfter, SentAt, FailingSince, WasReported) = (storageHash, 0, null, null, null, null, false);
        }
    }

    public void PlanUntil(long entryId, long afterTransaction) => (NextEntryId, NextAfter) = (entryId, afterTransaction);

    public void Reach(long entryId, DateTimeOffset now)
    {
        (LastEntryId, SentAt, FailingSince, WasReported) = (entryId, now, null, false);
        if (LastEntryId >= NextEntryId)
        {
            (NextEntryId, NextAfter) = (null, null);
        }
    }

    /// <returns>True if the owner should hear about it now.</returns>
    public bool Fail(DateTimeOffset now)
    {
        FailingSince ??= now;
        if (WasReported || now < FailingSince + Patience)
        {
            return false;
        }

        WasReported = true;
        return true;
    }
}
