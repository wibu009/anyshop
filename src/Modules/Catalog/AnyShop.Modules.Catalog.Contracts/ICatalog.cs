using System.Collections.ObjectModel;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Catalog.Contracts;

/// <summary>What other modules may use from the catalog.</summary>
public interface ICatalog
{
    /// <summary>The current values of all given variants. Refused if one of them does not exist.</summary>
    Task<Result<IReadOnlyDictionary<Guid, VariantInfo>>> GetVariantsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct);

    /// <summary>
    /// Locks the variants until the transaction ends and returns their current values. Every operation that
    /// changes stock calls this first. The result also has the ingredients of what is made to order (rule 2.15), locked in
    /// the same step. This also protects the stock levels, the units and the average cost.
    /// </summary>
    /// <param name="pricesFrom">For a till without a connection: the prices of a sale count that was going on then.</param>
    Task<Result<IReadOnlyDictionary<Guid, VariantInfo>>> LockVariantsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct, DateTimeOffset? pricesFrom = null);

    /// <summary>The active variant with this barcode, or else the one with this SKU.</summary>
    Task<VariantInfo?> FindByCodeAsync(string code, CancellationToken ct);

    /// <summary>Everything that the shop has ever sold, with its barcode, for a till without a connection.</summary>
    Task<IReadOnlyList<(VariantInfo Variant, string? Barcode)>> GetAllAsync(CancellationToken ct);

    /// <summary>The names of the given products with an SKU, because two can have the same name. Unknown ones are missing.</summary>
    Task<IReadOnlyDictionary<Guid, string>> GetProductNamesAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct);

    /// <summary>Which of these variants are made when somebody orders them. Null means all variants.</summary>
    Task<IReadOnlyList<Guid>> GetWithoutStockAsync(IReadOnlyCollection<Guid>? ids, CancellationToken ct);

    /// <summary>Changes the moving average cost. The variant must be locked. The caller saves the change.</summary>
    Task SetAverageCostAsync(Guid variantId, decimal averageCost, CancellationToken ct);
}
