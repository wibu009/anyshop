namespace AnyShop.Modules.Inventory.Domain.Stock;

public interface IStockRepository
{
    /// <summary>The levels of the variants at every location. Lock the variants before changing a level.</summary>
    Task<IReadOnlyList<StockLevel>> GetLevelsAsync(IReadOnlyCollection<Guid> variantIds, CancellationToken ct);

    void Add(StockLevel level);
    void Add(StockMovement movement);
}
