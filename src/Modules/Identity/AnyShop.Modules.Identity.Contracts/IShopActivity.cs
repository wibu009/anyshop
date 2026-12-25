namespace AnyShop.Modules.Identity.Contracts;

/// <summary>
/// Whether the shop already does business. Until then its owner is still setting it up, and sensitive changes do
/// not have to wait. The orders module implements it.
/// </summary>
public interface IShopActivity
{
    Task<bool> HasStartedAsync(CancellationToken ct);

    /// <summary>What the shop sold on an average day of the last 30, or 0 if it has not sold for a week yet.</summary>
    Task<decimal> GetAverageDayAsync(CancellationToken ct);
}
