using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Payments.Domain.CashShifts;

/// <summary>One cash drawer from opening to closing. A closed shift never changes (rule 7.7).</summary>
public sealed class CashShift
{
    private CashShift()
    {
    }

    public Guid Id { get; private set; }
    public Guid LocationId { get; private set; }

    /// <summary>The drawer. It has at most one open shift, so a shop with two drawers uses two names.</summary>
    public string Register { get; private set; } = null!;
    public decimal OpeningFloat { get; private set; }
    public DateTimeOffset OpenedAt { get; private set; }
    public Actor OpenedBy { get; private set; } = null!;

    public DateTimeOffset? ClosedAt { get; private set; }
    public Actor? ClosedBy { get; private set; }

    /// <summary>What the drawer should have held, copied when it was counted.</summary>
    public decimal? ExpectedCash { get; private set; }
    public decimal? CountedCash { get; private set; }
    public string? ClosingNote { get; private set; }

    public bool IsOpen => ClosedAt is null;

    /// <summary>Recorded, not hidden (rule 7.6). Negative if cash is missing.</summary>
    public decimal? Difference => CountedCash - ExpectedCash;

    public static CashShift Open(Guid id, Guid locationId, string register, decimal openingFloat, Actor actor, DateTimeOffset now) =>
        new() { Id = id, LocationId = locationId, Register = register, OpeningFloat = openingFloat, OpenedBy = actor, OpenedAt = now };

    public Result Close(decimal countedCash, decimal expectedCash, string? note, Actor actor, DateTimeOffset now)
    {
        if (!IsOpen)
        {
            return CashShiftErrors.Closed;
        }

        (CountedCash, ExpectedCash, ClosingNote, ClosedBy, ClosedAt) = (countedCash, expectedCash, note, actor, now);
        return Result.Success;
    }
}
