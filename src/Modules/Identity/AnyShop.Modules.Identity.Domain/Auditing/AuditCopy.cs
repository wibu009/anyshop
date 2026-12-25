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

    /// <summary>All entries up to this one have arrived.</summary>
    public long LastEntryId { get; private set; }
    public DateTimeOffset? SentAt { get; private set; }

    /// <summary>Since when nothing arrives any more. Empty while it works.</summary>
    public DateTimeOffset? FailingSince { get; private set; }
    public bool WasReported { get; private set; }

    public static AuditCopy Begin() => new() { Id = OnlyId };

    public void Reach(long entryId, DateTimeOffset now) => (LastEntryId, SentAt, FailingSince, WasReported) = (entryId, now, null, false);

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
