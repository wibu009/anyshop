namespace AnyShop.Modules.Catalog.Contracts;

/// <summary>What customers pay now, before the rules of the shop and discounts (rule 2.18). Every sale gets its prices here.</summary>
public interface IPriceList
{
    /// <param name="lines">Everything in the sale, because more of a product can be cheaper. A quantity of 0 asks for the price that is on the shelf.</param>
    /// <param name="at">For a till without a connection: the moment of its prices. Now if it is empty.</param>
    /// <returns>For each variant.</returns>
    Task<IReadOnlyDictionary<Guid, decimal>> GetAsync(IReadOnlyCollection<PricedQuantity> lines, PricePlace place, CancellationToken ct, DateTimeOffset? at = null);
}

public sealed record PricedQuantity(Guid VariantId, Guid ProductId, string Kind, decimal NormalPrice, decimal Quantity)
{
    public PricedQuantity(VariantInfo variant, decimal quantity)
        : this(variant.Id, variant.ProductId, variant.Kind, variant.Price, quantity)
    {
    }
}

/// <param name="LocationId">Where the counter is. Empty for the web shop, which has the normal prices.</param>
/// <param name="Group">Whoever buys belongs to it.</param>
public sealed record PricePlace(Guid? LocationId, PriceGroup? Group = null);

/// <param name="Percent">What the group pays less for everything that has no price of its own for it in this quantity.</param>
public sealed record PriceGroup(Guid Id, decimal Percent);

/// <summary>The groups of customers, which another module knows.</summary>
public interface IPriceGroups
{
    /// <summary>Whoever holds it decides which groups there are. Take it before the rows that belong to a group.</summary>
    const string LockKey = "customer-groups";

    Task<bool> ExistAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct);
}

/// <summary>The locations, which another module knows.</summary>
public interface IPriceLocations
{
    Task<bool> ExistAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct);
}
