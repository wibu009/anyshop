namespace AnyShop.Modules.Storefront.Contracts;

public interface IWebShop
{
    /// <summary>
    /// Whether the visitor may see the web shop: everyone once the owner turned it on, and before that only people who
    /// work in the shop.
    /// </summary>
    Task<bool> IsVisibleAsync(CancellationToken ct);

    /// <summary>Whether customers can order.</summary>
    Task<bool> IsOpenAsync(CancellationToken ct);

    /// <summary>The most pieces of one product in one order.</summary>
    Task<decimal> GetMostPiecesAsync(CancellationToken ct);
}
