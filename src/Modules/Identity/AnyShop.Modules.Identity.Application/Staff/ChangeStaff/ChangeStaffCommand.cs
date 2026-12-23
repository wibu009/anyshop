using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Identity.Application.Staff.ChangeStaff;

[OwnerOnly]
[Confirmed]
public sealed record ChangeStaffCommand(Guid Id, string? Name, Guid RoleId, bool AllLocations, List<Guid>? LocationIds) : ICommand<StaffResponse>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"staff:{Id}";
}
