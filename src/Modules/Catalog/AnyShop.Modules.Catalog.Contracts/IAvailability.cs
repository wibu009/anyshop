using AnyShop.Common.Domain;

namespace AnyShop.Modules.Catalog.Contracts;

/// <summary>
/// How much of each variant the web shop can sell now. The inventory module implements it, because it depends on
/// the catalog and not the other way round.
/// </summary>
public interface IAvailability
{
    /// <summary>Only variants that can be sold. Empty means all of them.</summary>
    /// <param name="locationId">Another location than the one of the web shop, for guests who sit there.</param>
    Task<IReadOnlyDictionary<Guid, decimal>> GetAsync(IReadOnlyCollection<Guid>? variantIds, CancellationToken ct, Guid? locationId = null);

    /// <summary>What customers can still order on top of the stock, before the goods are there (rule 5.26).</summary>
    Task<IReadOnlyDictionary<Guid, Preorder>> GetPreordersAsync(IReadOnlyCollection<Guid> variantIds, CancellationToken ct);
}

/// <param name="Most">How many.</param>
/// <param name="ExpectedOn">When the goods should come. It can be over already.</param>
public sealed record Preorder(decimal Most, DateOnly ExpectedOn);
