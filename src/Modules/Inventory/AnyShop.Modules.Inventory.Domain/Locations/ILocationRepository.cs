namespace AnyShop.Modules.Inventory.Domain.Locations;

public interface ILocationRepository
{
    Task<bool> ExistsAsync(Guid id, CancellationToken ct);
    Task<bool> ExistsAsync(string name, CancellationToken ct);
    Task<IReadOnlyList<Location>> GetAllAsync(CancellationToken ct);
    void Add(Location location);
}
