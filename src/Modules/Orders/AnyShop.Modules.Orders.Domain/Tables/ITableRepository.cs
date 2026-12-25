namespace AnyShop.Modules.Orders.Domain.Tables;

public interface ITableRepository
{
    /// <summary>A code that still works.</summary>
    Task<TableCode?> FindAsync(string code, CancellationToken ct);

    /// <summary>The codes of a location that still work.</summary>
    Task<IReadOnlyList<TableCode>> GetCodesAsync(Guid locationId, CancellationToken ct);

    Task<TableCode?> FindCodeAsync(Guid id, CancellationToken ct);

    /// <summary>Locked until the transaction ends.</summary>
    Task<GuestRequest?> LockRequestAsync(Guid id, CancellationToken ct);

    Task<int> CountWaitingAsync(Guid tableCodeId, CancellationToken ct);

    void Add(TableCode code);

    void Add(GuestRequest request);

    /// <summary>For a code that somebody misused: nobody has to refuse all of it by hand.</summary>
    Task ForgetWaitingAsync(Guid tableCodeId, CancellationToken ct);

    /// <summary>Notes can say something personal, and the tab has everything that counts.</summary>
    Task ForgetRequestsAsync(DateTimeOffset before, CancellationToken ct);
}
