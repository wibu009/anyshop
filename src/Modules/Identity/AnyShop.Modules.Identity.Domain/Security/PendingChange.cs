using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Identity.Domain.Security;

/// <summary>
/// A sensitive change that takes effect after a delay, so the real owner has time to stop it. The record stays as
/// history.
/// </summary>
public sealed class PendingChange
{
    public static readonly TimeSpan Delay = TimeSpan.FromHours(24);

    /// <summary>
    /// If no message can be sent for this long, the change takes effect anyway. Otherwise a broken mail server could
    /// never be repaired by changing the address.
    /// </summary>
    public static readonly TimeSpan LongestDelay = TimeSpan.FromDays(7);

    private PendingChange()
    {
    }

    public Guid Id { get; private set; }
    public ChangeKind Kind { get; private set; }

    /// <summary>One line for people.</summary>
    public string Summary { get; private set; } = null!;

    /// <summary>What to change, as JSON. Never holds a secret in plain text, and is emptied when the change is closed.</summary>
    public string Content { get; private set; } = null!;
    public ChangeStatus Status { get; private set; }
    public Actor RequestedBy { get; private set; } = null!;
    public DateTimeOffset RequestedAt { get; private set; }
    public DateTimeOffset EffectiveAt { get; private set; }
    public DateTimeOffset? ClosedAt { get; private set; }

    public static PendingChange Request(ChangeKind kind, string summary, string content, bool isImmediate, Actor actor, DateTimeOffset now) =>
        new()
        {
            Id = Guid.CreateVersion7(), Kind = kind, Summary = summary, Content = content, Status = ChangeStatus.Waiting, RequestedBy = actor,
            RequestedAt = now, EffectiveAt = isImmediate ? now : now + Delay,
        };

    public bool IsDue(DateTimeOffset now) => Status == ChangeStatus.Waiting && now >= EffectiveAt;

    /// <summary>
    /// The owner gets the message now, perhaps much later than the change was asked for, and still needs time to react.
    /// </summary>
    public void GiveTimeFrom(DateTimeOffset now)
    {
        if (Status == ChangeStatus.Waiting && EffectiveAt < now + (Delay / 2))
        {
            var latest = RequestedAt + LongestDelay;
            EffectiveAt = now + Delay < latest ? now + Delay : latest > EffectiveAt ? latest : EffectiveAt;
        }
    }

    /// <summary>After an emergency, the owner gets the whole time once more to find what a thief asked for.</summary>
    public void WaitAgain(DateTimeOffset now)
    {
        if (Status == ChangeStatus.Waiting && EffectiveAt < now + Delay)
        {
            EffectiveAt = now + Delay;
        }
    }

    public void Apply(DateTimeOffset now) => Close(ChangeStatus.Applied, now);

    public Result Cancel(DateTimeOffset now)
    {
        if (Status == ChangeStatus.Applied)
        {
            return SecurityErrors.AlreadyApplied;
        }

        if (Status == ChangeStatus.Waiting)
        {
            Close(ChangeStatus.Cancelled, now);
        }

        return Result.Success;
    }

    private void Close(ChangeStatus status, DateTimeOffset now) => (Status, ClosedAt, Content) = (status, now, "{}");
}
