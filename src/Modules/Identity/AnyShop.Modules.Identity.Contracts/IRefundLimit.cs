namespace AnyShop.Modules.Identity.Contracts;

/// <summary>
/// The ceiling for cash refunds of the whole shop. It also holds for the owner, so a stolen owner account cannot
/// empty the drawer with refunds. Cash that is taken out for another reason is recorded, but not limited. That is why it belongs to the security settings and not to the configuration.
/// </summary>
public interface IRefundLimit
{
    /// <summary>The most cash that all refunds of 24 hours may add up to, or null without a limit.</summary>
    Task<decimal?> GetAsync(CancellationToken ct);
}
