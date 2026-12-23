using AnyShop.Modules.Identity.Domain.Roles;

namespace AnyShop.Modules.Identity.Application.Users;

/// <param name="LocationIds">Empty (null) for all locations.</param>
/// <param name="HasPasskey">Then the passkey confirms sensitive changes, and otherwise the password.</param>
public sealed record UserResponse(
    Guid Id, string Email, string Name, string Type, bool IsOwner, string? Role, IReadOnlyList<string> Permissions,
    IReadOnlyCollection<Guid>? LocationIds, bool HasPasskey, bool MustChangePassword);
