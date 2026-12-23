using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Identity.Application.Staff.DisableStaff;

/// <param name="IsDisabled">False lets the person sign in again.</param>
[OwnerOnly]
public sealed record DisableStaffCommand(Guid Id, bool IsDisabled) : ICommand<StaffResponse>;
