namespace AnyShop.Modules.Orders.Domain.Tabs;

public interface ITabRepository
{
    /// <summary>With its lines, locked until the transaction ends.</summary>
    Task<Tab?> LockAsync(Guid id, CancellationToken ct);

    /// <summary>Names count as equal in any letter case. Lock the names of the location first.</summary>
    Task<bool> IsNameTakenAsync(Guid locationId, string name, Guid exceptId, CancellationToken ct);

    void Add(Tab tab);
}
