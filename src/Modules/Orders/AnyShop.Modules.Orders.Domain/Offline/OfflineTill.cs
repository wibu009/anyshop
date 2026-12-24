using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Orders.Domain.Offline;

public enum TillStatus
{
    /// <summary>Somebody asked for it. The owner has not allowed it yet.</summary>
    Waiting,
    Allowed,

    /// <summary>For good, for example because the computer was stolen. What it still sends needs a review (rule 8.5).</summary>
    Blocked,
}

/// <summary>A browser that may sell while the connection is gone.</summary>
public sealed class OfflineTill
{
    private OfflineTill()
    {
    }

    /// <summary>Only the browser itself and the server know it.</summary>
    public Guid Id { get; private set; }

    /// <summary>Counts up. The order numbers of the till start with it, so they never collide (rule 5.8).</summary>
    public int Number { get; private set; }
    public string Name { get; private set; } = null!;
    public Guid LocationId { get; private set; }
    public TillStatus Status { get; private set; }
    public DateTimeOffset RequestedAt { get; private set; }
    public Actor RequestedBy { get; private set; } = null!;
    public DateTimeOffset? DecidedAt { get; private set; }

    public string Prefix => $"T{Number}-";

    public static OfflineTill Request(Guid id, int number, string name, Guid locationId, Actor actor, DateTimeOffset now) =>
        new() { Id = id, Number = number, Name = name, LocationId = locationId, Status = TillStatus.Waiting, RequestedAt = now, RequestedBy = actor };

    public Result Allow(DateTimeOffset now)
    {
        if (Status == TillStatus.Blocked)
        {
            return OfflineErrors.TillBlocked;
        }

        (Status, DecidedAt) = (TillStatus.Allowed, now);
        return Result.Success;
    }

    public void Block(DateTimeOffset now) => (Status, DecidedAt) = (TillStatus.Blocked, now);
}
