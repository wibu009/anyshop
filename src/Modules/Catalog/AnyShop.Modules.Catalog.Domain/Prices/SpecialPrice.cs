namespace AnyShop.Modules.Catalog.Domain.Prices;

/// <summary>
/// Another price than the normal one (rule 2.18): at a location, for a group of customers, or from a quantity on. The first
/// replaces the normal price there, and of the others the customer gets the lowest one.
/// </summary>
public sealed class SpecialPrice
{
    private SpecialPrice()
    {
    }

    public Guid Id { get; private set; }
    public Guid VariantId { get; private set; }

    /// <summary>Set for the price of a location. It has neither a group nor a quantity then.</summary>
    public Guid? LocationId { get; private set; }

    /// <summary>Empty for everybody.</summary>
    public Guid? GroupId { get; private set; }

    /// <summary>Counted over all variants of the product in one sale. 0 for any quantity.</summary>
    public decimal FromQuantity { get; private set; }
    public decimal Price { get; private set; }

    public static SpecialPrice Create(Guid variantId, Guid? locationId, Guid? groupId, decimal fromQuantity, decimal price) =>
        new() { Id = Guid.CreateVersion7(), VariantId = variantId, LocationId = locationId, GroupId = groupId, FromQuantity = fromQuantity, Price = price };
}

public interface ISpecialPriceRepository
{
    Task<IReadOnlyList<SpecialPrice>> GetAsync(IReadOnlyCollection<Guid> variantIds, CancellationToken ct);
    void Replace(IEnumerable<SpecialPrice> old, IEnumerable<SpecialPrice> prices);
}
