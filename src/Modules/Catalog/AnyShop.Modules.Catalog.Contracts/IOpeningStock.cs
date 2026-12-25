using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Catalog.Contracts;

/// <summary>
/// What a shop has of its products when it begins with AnyShop. The inventory module implements it, because it depends on the
/// catalog and not the other way round.
/// </summary>
public interface IOpeningStock
{
    /// <summary>Receives the goods of new products, so the stock and its cost come from the same ledger as always. Call it inside of a transaction.</summary>
    Task<Result> ReceiveAsync(Guid importId, Guid locationId, IReadOnlyList<OpeningStockLine> lines, CancellationToken ct);
}

/// <param name="Serials">One for each piece, only for products that are counted by serial number.</param>
public sealed record OpeningStockLine(Guid VariantId, decimal Quantity, decimal UnitCost, IReadOnlyList<string>? Serials);
