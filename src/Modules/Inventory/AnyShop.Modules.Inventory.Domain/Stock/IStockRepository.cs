using System.Collections.ObjectModel;

namespace AnyShop.Modules.Inventory.Domain.Stock;

public interface IStockRepository
{
    /// <summary>The levels of the variants at every location. Lock the variants before changing a level.</summary>
    Task<IReadOnlyList<StockLevel>> GetLevelsAsync(IReadOnlyCollection<Guid> variantIds, CancellationToken ct);

    /// <summary>Lock the variants before changing a unit.</summary>
    Task<IReadOnlyList<StockUnit>> GetUnitsAsync(IReadOnlyCollection<Guid> unitIds, CancellationToken ct);

    Task<IReadOnlyList<StockUnit>> GetUnitsBySerialAsync(
        IReadOnlyCollection<Guid> variantIds, IReadOnlyCollection<string> serials, CancellationToken ct);

    /// <summary>The pieces in the building, also those that an order holds.</summary>
    Task<IReadOnlyList<StockUnit>> GetUnitsOnHandAsync(Guid variantId, Guid locationId, CancellationToken ct);

    /// <summary>The last ledger entry of each variant that ever moved. Lock the variants first, so no other one is on its way.</summary>
    Task<IReadOnlyDictionary<Guid, long>> GetLastMovementIdsAsync(IReadOnlyCollection<Guid> variantIds, CancellationToken ct);

    /// <summary>What moved at the location after the given ledger entry.</summary>
    Task<IReadOnlyList<StockMovement>> GetMovementsAfterAsync(Guid variantId, Guid locationId, long movementId, CancellationToken ct);

    /// <summary>What an order holds now.</summary>
    Task<IReadOnlyList<StockReservation>> GetActiveReservationsAsync(Guid orderId, CancellationToken ct);

    /// <summary>The order that still waits for this piece, even if it was lost in between.</summary>
    Task<StockReservation?> FindActiveReservationAsync(Guid unitId, CancellationToken ct);

    void Add(StockLevel level);
    void Add(StockUnit unit);
    void Add(StockMovement movement);
    void Add(StockReservation reservation);
}
