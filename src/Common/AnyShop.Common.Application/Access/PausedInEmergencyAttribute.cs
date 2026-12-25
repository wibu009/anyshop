using AnyShop.Common.Domain.Results;

namespace AnyShop.Common.Application.Access;

/// <summary>
/// What a thief would want to do: get money out, change prices or settings, or let somebody in. It waits while the owner has
/// stopped the shop. Selling goes on, and so does everything that closes a door.
/// </summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class PausedInEmergencyAttribute : Attribute
{
    /// <summary>The owner in person can still do it after a confirmation, to repair what a thief did to a shop that goes on selling.</summary>
    public bool ExceptOwner { get; init; }

    /// <summary>Why it is refused while the shop is stopped, or null.</summary>
    public Error? Check(Access access, DateTimeOffset now) =>
        ExceptOwner && access is { IsOwner: true, Actor.IsHuman: true } ? new ConfirmedAttribute().Check(access, now) : AccessErrors.Stopped;
}
