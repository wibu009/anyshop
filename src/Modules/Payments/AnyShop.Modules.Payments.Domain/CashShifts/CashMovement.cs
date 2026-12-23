using AnyShop.Common.Domain;

namespace AnyShop.Modules.Payments.Domain.CashShifts;

/// <summary>Cash that went in or out for another reason than a sale, such as change from the bank. Rows are only ever added.</summary>
public sealed class CashMovement
{
    private CashMovement()
    {
    }

    public Guid Id { get; private set; }
    public Guid CashShiftId { get; private set; }
    public CashMovementKind Kind { get; private set; }
    public decimal Amount { get; private set; }
    public string Reason { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }
    public Actor Actor { get; private set; } = null!;
    public string Fingerprint { get; private set; } = null!;

    public static CashMovement Create(
        Guid id, Guid cashShiftId, CashMovementKind kind, decimal amount, string reason, Actor actor, string fingerprint, DateTimeOffset now) =>
        new()
        {
            Id = id, CashShiftId = cashShiftId, Kind = kind, Amount = amount, Reason = reason, Actor = actor, Fingerprint = fingerprint,
            CreatedAt = now,
        };
}
