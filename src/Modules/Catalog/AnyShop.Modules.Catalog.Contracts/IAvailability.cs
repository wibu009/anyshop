using AnyShop.Common.Domain;

namespace AnyShop.Modules.Catalog.Contracts;

/// <summary>
/// How much of each variant the web shop can sell now. The inventory module implements it, because it depends on
/// the catalog and not the other way round.
/// </summary>
public interface IAvailability
{
    /// <summary>Only variants that can be sold. Empty means all of them.</summary>
    Task<IReadOnlyDictionary<Guid, decimal>> GetAsync(IReadOnlyCollection<Guid>? variantIds, CancellationToken ct);
}
