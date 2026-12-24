namespace AnyShop.Modules.Inventory.Domain.Locations;

public interface ILocationRepository
{
    /// <summary>Inside a transaction, nobody can close the location before the transaction ends.</summary>
    Task<Location?> FindAsync(Guid id, CancellationToken ct);

    /// <summary>Waits until everything that happens there right now is done.</summary>
    Task<Location?> LockAsync(Guid id, CancellationToken ct);
    /// <summary>Locks all of them, in the same order as everybody else, so nobody waits for the other one forever (rule 3.5).</summary>
    Task<IReadOnlyList<Location>> LockAllAsync(CancellationToken ct);

    /// <summary>Without the goods that are on their way.</summary>
    Task<IReadOnlyList<Location>> GetAllAsync(CancellationToken ct);
    void Add(Location location);
}
