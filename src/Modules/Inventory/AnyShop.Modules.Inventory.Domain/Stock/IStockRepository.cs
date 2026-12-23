namespace AnyShop.Modules.Inventory.Domain.Stock;

public interface IStockRepository
{
    /// <summary>The levels of the variants at every location. Lock the variants before changing a level.</summary>
    Task<IReadOnlyList<StockLevel>> GetLevelsAsync(IReadOnlyCollection<Guid> variantIds, CancellationToken ct);

    /// <summary>Lock the variants before changing a unit.</summary>
    Task<IReadOnlyList<StockUnit>> GetUnitsAsync(IReadOnlyCollection<Guid> unitIds, CancellationToken ct);

    Task<IReadOnlyList<StockUnit>> GetUnitsBySerialAsync(
        IReadOnlyCollection<Guid> variantIds, IReadOnlyCollection<string> serials, CancellationToken ct);

    void Add(StockLevel level);
    void Add(StockUnit unit);
    void Add(StockMovement movement);
}
