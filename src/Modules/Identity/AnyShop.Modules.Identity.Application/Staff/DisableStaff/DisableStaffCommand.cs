using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Identity.Application.Staff.DisableStaff;

/// <summary>Needs no confirmation, because closing an account has to be quick.</summary>
[OwnerOnly]
public sealed record DisableStaffCommand(Guid Id) : ICommand<StaffResponse>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => $"staff:{Id}";
}
