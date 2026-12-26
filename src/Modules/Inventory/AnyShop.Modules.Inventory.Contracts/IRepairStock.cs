using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Inventory.Contracts;

/// <summary>Goods that the shop uses for a repair at its own cost (rule 7.13). Must run inside a transaction.</summary>
public interface IRepairStock
{
    /// <summary>Takes them out of the stock as a write-off. Refused if there is not enough that nobody holds.</summary>
    /// <param name="id">Chosen by the client. The same request again takes nothing.</param>
    /// <returns>What left, or null if it did before.</returns>
    Task<Result<IReadOnlyList<StockLine>?>> UseAsync(Guid id, Guid locationId, IReadOnlyCollection<UsedGoods> goods, string note, CancellationToken ct);

    /// <summary>Which of these pieces the buyer of the order still has. The shop may have bought one back and sold it again (rule 7.5).</summary>
    Task<IReadOnlyCollection<(Guid UnitId, Guid OrderId)>> GetStillSoldAsync(IReadOnlyCollection<(Guid UnitId, Guid OrderId)> pieces, CancellationToken ct);
}

/// <param name="Serial">Only for products that are counted by serial number. Then the quantity can be left out.</param>
public sealed record UsedGoods(Guid VariantId, decimal? Quantity, string? Serial = null);
