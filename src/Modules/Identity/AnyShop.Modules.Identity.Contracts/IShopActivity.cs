namespace AnyShop.Modules.Identity.Contracts;

/// <summary>
/// Whether the shop already does business. Until then its owner is still setting it up, and sensitive changes do
/// not have to wait. The orders module implements it.
/// </summary>
public interface IShopActivity
{
    Task<bool> HasStartedAsync(CancellationToken ct);
}
