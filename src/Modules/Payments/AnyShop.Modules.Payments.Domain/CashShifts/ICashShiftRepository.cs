namespace AnyShop.Modules.Payments.Domain.CashShifts;

public interface ICashShiftRepository
{
    Task<CashShift?> FindAsync(Guid id, CancellationToken ct);

    /// <summary>
    /// Locks the shift until the transaction ends and loads it. For closing it and for taking cash out: both need
    /// to know what is in the drawer.
    /// </summary>
    Task<CashShift?> LockAsync(Guid id, CancellationToken ct);

    /// <summary>Keeps the shift open until the transaction ends. Many sales can hold it at the same time.</summary>
    Task<CashShift?> KeepOpenAsync(Guid id, CancellationToken ct);

    Task<IReadOnlyList<Guid>> GetOpenIdsAsync(Guid locationId, CancellationToken ct);
    Task<CashFlow> GetCashFlowAsync(CashShift shift, CancellationToken ct);
    Task<CashMovement?> FindMovementAsync(Guid id, CancellationToken ct);
    void Add(CashShift shift);
    void Add(CashMovement movement);
}
