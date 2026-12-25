namespace AnyShop.Common.Application.Access;

/// <summary>
/// What a thief would want to do: get money out, change prices or settings, or let somebody in. It waits while the owner has
/// stopped the shop. Selling goes on, and so does everything that closes a door.
/// </summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class PausedInEmergencyAttribute : Attribute;
