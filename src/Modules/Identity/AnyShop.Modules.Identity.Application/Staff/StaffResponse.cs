using AnyShop.Modules.Identity.Domain.Users;

namespace AnyShop.Modules.Identity.Application.Staff;

/// <param name="LocationIds">Empty if the account works at all locations.</param>
public sealed record StaffResponse(
    Guid Id, string Email, string Name, Guid RoleId, bool AllLocations, IReadOnlyList<Guid> LocationIds, bool IsDisabled, bool MustChangePassword,
    bool HasPasskey, bool HasAuthenticator)
{
    internal static StaffResponse From(User u, bool hasPasskey, bool hasAuthenticator) =>
        new(u.Id, u.Email, u.Name, u.RoleId!.Value, u.AllLocations, u.LocationIds, u.IsDisabled, u.MustChangePassword, hasPasskey,
            hasAuthenticator);
}
