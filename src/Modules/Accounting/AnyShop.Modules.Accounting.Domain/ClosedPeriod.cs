using AnyShop.Common.Domain;

namespace AnyShop.Modules.Accounting.Domain;

/// <summary>
/// Somebody checked the books of these days and gave them to the accountant. Nobody writes expenses into them any more, and
/// the books say so if something changed later anyway, such as a sale of a till that arrived late.
/// </summary>
public sealed class ClosedPeriod
{
    private ClosedPeriod()
    {
    }

    public Guid Id { get; private set; }
    public DateOnly From { get; private set; }

    /// <summary>The last day, included.</summary>
    public DateOnly To { get; private set; }

    /// <summary>What the books added up to, by name.</summary>
    public Dictionary<string, decimal> Totals { get; private set; } = null!;
    public DateTimeOffset ClosedAt { get; private set; }
    public Actor ClosedBy { get; private set; } = null!;
    public DateTimeOffset? OpenedAt { get; private set; }
    public Actor? OpenedBy { get; private set; }
    public string? OpenedWhy { get; private set; }

    public static ClosedPeriod Create(Guid id, DateOnly from, DateOnly to, Dictionary<string, decimal> totals, Actor actor, DateTimeOffset now) =>
        new() { Id = id, From = from, To = to, Totals = totals, ClosedBy = actor, ClosedAt = now };

    public void Open(string why, Actor actor, DateTimeOffset now) => (OpenedWhy, OpenedBy, OpenedAt) = (why, actor, now);
}
