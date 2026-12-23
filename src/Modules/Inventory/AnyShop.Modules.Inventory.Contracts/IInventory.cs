using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Inventory.Contracts;

/// <summary>
/// What other modules may use from inventory. Callers must have locked the variants first, inside the
/// transaction that also saves their own part.
/// </summary>
public interface IInventory
{
    Task<Result> CheckLocationAsync(Guid locationId, CancellationToken ct);

    /// <summary>Takes sold goods out of stock. Refused if there is not enough (rule 3.4).</summary>
    Task<Result> IssueForSaleAsync(Guid orderId, Guid locationId, IReadOnlyCollection<StockLine> lines, CancellationToken ct);

    /// <summary>Puts returned goods in resellable condition back into stock at their original cost (rule 4.4).</summary>
    Task TakeBackAsync(Guid returnId, Guid locationId, IReadOnlyCollection<StockLine> lines, CancellationToken ct);
}
