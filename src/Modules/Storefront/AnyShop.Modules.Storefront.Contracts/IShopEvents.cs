namespace AnyShop.Modules.Storefront.Contracts;

public interface IShopEvents
{
    /// <summary>The lower prices of the event that is going on at a moment (rule 2.7).</summary>
    Task<Sale> GetSaleAsync(DateTimeOffset at, CancellationToken ct);
}

/// <param name="IsOnlyOnline">The counter keeps the normal prices.</param>
/// <param name="Offers">Empty if there is no sale.</param>
public sealed record Sale(bool IsOnlyOnline, IReadOnlyList<Offer> Offers);

/// <summary>So much less for one product, for all products of a kind, or for everything if both are empty.</summary>
/// <param name="Kind">The key of a product type.</param>
public sealed record Offer(string? Kind, Guid? ProductId, decimal Percent);
