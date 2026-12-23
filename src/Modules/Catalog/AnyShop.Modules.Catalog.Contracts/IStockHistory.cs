namespace AnyShop.Modules.Catalog.Contracts;

/// <summary>
/// What the catalog needs to know about stock. The inventory module implements it, because it depends on the
/// catalog and not the other way round.
/// </summary>
public interface IStockHistory
{
    /// <summary>Whether any of the variants ever moved. Lock them first, so none can start moving afterwards.</summary>
    Task<bool> AnyAsync(IReadOnlyCollection<Guid> variantIds, CancellationToken ct);
}
