using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Inventory.Contracts;

/// <summary>Goods that the shop uses for a repair at its own cost (rule 7.13). Must run inside a transaction.</summary>
public interface IRepairStock
{
    /// <summary>Takes them out of the stock as a write-off. Refused if there is not enough that nobody holds.</summary>
    /// <param name="id">Chosen by the caller, who knows whether it happened already.</param>
    Task<Result<IReadOnlyList<StockLine>>> UseAsync(Guid id, Guid locationId, IReadOnlyCollection<UsedGoods> goods, string note, CancellationToken ct);
}

/// <param name="Serial">Only for products that are counted by serial number. Then the quantity can be left out.</param>
public sealed record UsedGoods(Guid VariantId, decimal? Quantity, string? Serial = null);
