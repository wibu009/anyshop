using AnyShop.Common.Domain;

namespace AnyShop.Common.Application.Access;

/// <summary>What the account behind the current request may do. Loaded again for every request.</summary>
/// <param name="LocationIds">The locations the account works at, or null for all.</param>
/// <param name="MaxDiscountPercent">The largest discount the account may give on one sale.</param>
/// <param name="MaxRefund">The most cash the account may pay back for one return, or null without a limit.</param>
/// <param name="HasPasskey">Then only the passkey confirms a sensitive change.</param>
/// <param name="Confirmation">The last time the person proved again who they are.</param>
public sealed record Access(
    Actor Actor, bool IsOwner, IReadOnlySet<Permission> Permissions, IReadOnlyCollection<Guid>? LocationIds, decimal MaxDiscountPercent,
    decimal? MaxRefund, bool HasPasskey, Confirmation? Confirmation)
{
    /// <summary>Everything, everywhere. Actions for people still refuse an AI.</summary>
    public static Access ForOwner(Actor actor, bool hasPasskey, Confirmation? confirmation) =>
        new(actor, IsOwner: true, Enum.GetValues<Permission>().ToHashSet(), LocationIds: null, 100, MaxRefund: null, hasPasskey, confirmation);

    public bool Has(Permission permission) => Permissions.Contains(permission);

    public bool CanUse(Guid locationId) => LocationIds is null || LocationIds.Contains(locationId);
}
