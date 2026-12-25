using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Modules.Identity.Domain.Users;

namespace AnyShop.Modules.Identity.Application.Staff.CreateStaff;

/// <param name="Password">Chosen by the owner and told in person. The new member has to replace it at the first sign-in.</param>
[OwnerOnly]
[Confirmed]
[PausedInEmergency]
public sealed record CreateStaffCommand(string? Email, string? Name, string? Password, Guid RoleId, bool AllLocations, List<Guid>? LocationIds)
    : ICommand<StaffResponse>
{
    /// <summary>Never reveals the password, even if someone logs the command.</summary>
    public override string ToString() => nameof(CreateStaffCommand);
}
