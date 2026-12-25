using AnyShop.Modules.Identity.Domain.Roles;

namespace AnyShop.Modules.Identity.Application.Users;

/// <param name="LocationIds">Empty (null) for all locations.</param>
/// <param name="HasPasskey">Then the passkey confirms sensitive changes, and otherwise the password.</param>
/// <param name="Authenticator">Empty without an authenticator app. With one, its code belongs to the password.</param>
/// <param name="StoppedAt">Since when refunds and settings wait, because the owner stopped the shop.</param>
/// <param name="MustAddSecondStep">The role asks for a passkey or an authenticator app, and there is none yet.</param>
public sealed record UserResponse(
    Guid Id, string Email, string Name, string Type, bool IsOwner, string? Role, IReadOnlyList<string> Permissions,
    IReadOnlyCollection<Guid>? LocationIds, bool HasPasskey, bool MustChangePassword,
    AuthenticatorResponse? Authenticator, bool MustAddSecondStep, DateTimeOffset? StoppedAt);

/// <param name="RecoveryCodesLeft">Each works once. New ones come with setting up the app again.</param>
public sealed record AuthenticatorResponse(DateTimeOffset AddedAt, int RecoveryCodesLeft);
