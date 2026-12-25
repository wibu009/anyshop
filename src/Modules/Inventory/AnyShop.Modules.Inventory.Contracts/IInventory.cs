using System.Collections.ObjectModel;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Inventory.Contracts;

/// <summary>
/// What other modules may use from inventory. Before anything that changes stock, callers must have locked the
/// variants, inside the transaction that also saves their own part.
/// </summary>
public interface IInventory
{
    /// <summary>
    /// Refused if the location does not exist or is closed, or if the current account does not work there. Inside a
    /// transaction, nobody can close it before the transaction ends.
    /// </summary>
    /// <param name="alsoClosed">For what already happened there.</param>
    Task<Result> CheckLocationAsync(Guid locationId, CancellationToken ct, bool alsoClosed = false);

    /// <summary>What customers may know about a location.</summary>
    Task<PlaceInfo> GetPlaceAsync(Guid locationId, CancellationToken ct);

    /// <summary>The ID of a location by its name.</summary>
    Task<Guid?> FindLocationAsync(string name, CancellationToken ct);

    /// <summary>The pieces with these serial numbers. Refused if one of them is not in stock at the location.</summary>
    Task<Result<IReadOnlyDictionary<SerialNumber, UnitInfo>>> FindUnitsAsync(
        Guid locationId, IReadOnlyCollection<SerialNumber> serials, CancellationToken ct, bool alsoReserved = false);

    /// <summary>The piece in stock at the location whose serial number was scanned.</summary>
    Task<UnitInfo?> FindUnitAsync(Guid locationId, string serial, CancellationToken ct);

    /// <summary>Takes sold goods out of stock. Refused if there is not enough (rule 3.4).</summary>
    Task<Result> IssueForSaleAsync(Guid orderId, Guid locationId, IReadOnlyCollection<StockLine> lines, CancellationToken ct);

    /// <summary>All pieces with a serial number that can be sold at the location, for a till without a connection.</summary>
    Task<IReadOnlyList<UnitInfo>> GetFreeUnitsAsync(Guid locationId, CancellationToken ct);

    /// <summary>The pieces with these serial numbers, wherever they are, and whether they are at the location. An order may hold them.</summary>
    Task<IReadOnlyDictionary<SerialNumber, (UnitInfo Unit, bool IsHere)>> FindAnyUnitsAsync(
        Guid locationId, IReadOnlyCollection<SerialNumber> serials, CancellationToken ct);

    /// <summary>Which of these products were counted at the location after this moment.</summary>
    Task<IReadOnlyCollection<Guid>> GetCountedSinceAsync(Guid locationId, IReadOnlyCollection<Guid> variantIds, DateTimeOffset since, CancellationToken ct);

    /// <summary>
    /// Takes goods out of stock that are gone already, because they were sold without a connection. The stock may become
    /// negative, and it does not matter whether an online order holds the goods (rules 8.2 and 8.3).
    /// </summary>
    /// <returns>What does not fit, in words.</returns>
    Task<IReadOnlyList<string>> IssueForOfflineSaleAsync(Guid orderId, Guid locationId, IReadOnlyCollection<StockLine> lines, CancellationToken ct);

    /// <summary>
    /// Takes out what the kitchen used for an order (rule 2.15). Nobody weighs every spoon, so this never stops a sale: the
    /// stock can become negative until somebody counts it.
    /// </summary>
    Task UseIngredientsAsync(Guid orderId, Guid locationId, IReadOnlyCollection<StockLine> lines, CancellationToken ct, Actor? actor = null);

    /// <summary>Which of these online orders hold goods that are not there any more.</summary>
    Task<IReadOnlyCollection<Guid>> GetOrdersWithMissingGoodsAsync(IReadOnlyCollection<Guid> orderIds, CancellationToken ct);

    /// <summary>The location whose stock the web shop sells.</summary>
    Task<Guid?> FindOnlineLocationAsync(CancellationToken ct);

    /// <summary>The oldest pieces that nobody holds. Pieces with a price of their own are only sold at the counter.</summary>
    Task<IReadOnlyList<UnitInfo>> FindFreeUnitsAsync(Guid locationId, Guid variantId, int count, CancellationToken ct);

    /// <summary>Holds goods for an online order. Refused if there is not enough left (rules 3.4 and 5.3).</summary>
    /// <returns>The variants that the order waits for, because the goods are not there yet (rule 5.26).</returns>
    Task<Result<IReadOnlyCollection<Guid>>> ReserveAsync(Guid orderId, Guid locationId, IReadOnlyCollection<StockLine> lines, CancellationToken ct);

    /// <summary>Gives up what an order still holds. Safe to repeat.</summary>
    Task ReleaseAsync(Guid orderId, CancellationToken ct);

    /// <summary>
    /// Takes goods out of stock that the order holds. Refused if they turned out to be broken or lost in the meantime.
    /// </summary>
    /// <param name="actor">A carrier that took them, if nobody of the shop said so.</param>
    Task<Result> IssueReservedAsync(Guid orderId, Guid locationId, IReadOnlyCollection<StockLine> lines, CancellationToken ct, Actor? actor = null);

    /// <summary>Puts returned goods back into stock at their original cost, unless they are damaged (rules 4.4 and 7.2).</summary>
    /// <param name="earlierReturnIds">The other returns of this order, because each piece goes back into the batch that it came from.</param>
    Task<Result> TakeBackAsync(
        Guid returnId, Guid orderId, IReadOnlyCollection<Guid> earlierReturnIds, Guid locationId, IReadOnlyCollection<TakenBackLine> lines, CancellationToken ct);
}
