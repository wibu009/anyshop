using AnyShop.Common.Domain;

namespace AnyShop.Common.Application.Access;

/// <summary>What the account behind the current request may do. Loaded again for every request.</summary>
/// <param name="LocationIds">The locations the account works at, or null for all.</param>
/// <param name="MaxDiscountPercent">The largest discount the account may give on one sale.</param>
/// <param name="MaxRefund">The most cash the account may pay back for one order, or null without a limit.</param>
/// <param name="HasPasskey">Then only the passkey confirms a sensitive change.</param>
/// <param name="Confirmation">The last time the person proved again who they are.</param>
/// <param name="SessionVersion">The number that the session of this request was checked with.</param>
/// <param name="Job">Only for an AI worker, which can do nothing else.</param>
/// <param name="SessionId">Only for somebody in a browser.</param>
/// <param name="MissesSecondStep">The role asks for a passkey or an authenticator app. Until there is one, the account can do nothing else.</param>
public sealed record Access(
    Actor Actor, bool IsOwner, IReadOnlySet<Permission> Permissions, IReadOnlyCollection<Guid>? LocationIds, decimal MaxDiscountPercent,
    decimal? MaxRefund, bool HasPasskey, Confirmation? Confirmation, int SessionVersion = 0, AiJob? Job = null,
    Guid? SessionId = null, bool MissesSecondStep = false)
{
    /// <summary>Everything, everywhere. Actions for people still refuse an AI.</summary>
    public static Access ForOwner(Actor actor, bool hasPasskey, Confirmation? confirmation, int sessionVersion, Guid? sessionId = null) =>
        new(actor, IsOwner: true, Enum.GetValues<Permission>().ToHashSet(), LocationIds: null, 100, MaxRefund: null, hasPasskey, confirmation, sessionVersion,
            SessionId: sessionId);

    public bool Has(Permission permission) => Permissions.Contains(permission);

    public bool CanUse(Guid locationId) => LocationIds is null || LocationIds.Contains(locationId);
}
