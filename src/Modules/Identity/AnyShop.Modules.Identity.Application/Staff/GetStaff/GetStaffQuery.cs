using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Identity.Application.Staff.GetStaff;

[OwnerOnly]
public sealed record GetStaffQuery : IQuery<IReadOnlyList<StaffResponse>>;
