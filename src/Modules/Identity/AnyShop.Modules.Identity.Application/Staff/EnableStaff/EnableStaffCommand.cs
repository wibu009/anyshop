using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Identity.Application.Staff.EnableStaff;

/// <summary>Lets a person sign in again with their old password and passkeys.</summary>
[OwnerOnly]
[Confirmed]
[PausedInEmergency]
public sealed record EnableStaffCommand(Guid Id) : ICommand<StaffResponse>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"staff:{Id}";
}
