namespace AnyShop.Modules.Inventory.Domain.Counts;

public interface ICountRepository
{
    Task<bool> ExistsAsync(Guid id, CancellationToken ct);

    /// <summary>Locks the count until the transaction ends and loads it with its lines.</summary>
    Task<StockCount?> LockAsync(Guid id, CancellationToken ct);

    /// <summary>The variants that have or had stock at the location.</summary>
    Task<IReadOnlyList<Guid>> GetStockedVariantIdsAsync(Guid locationId, CancellationToken ct);

    /// <summary>The serial numbers in stock at the location, by variant.</summary>
    Task<ILookup<Guid, string>> GetSerialsInStockAsync(Guid locationId, IReadOnlyCollection<Guid> variantIds, CancellationToken ct);

    void Add(StockCount count);
}
