using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Identity.Application.Roles.SaveRole;

/// <param name="Id">Empty for a new role.</param>
[OwnerOnly]
[Confirmed]
public sealed record SaveRoleCommand(
    Guid? Id, string? Name, List<string>? Permissions, decimal? MaxDiscountPercent, decimal? MaxRefund, bool NeedsSecondStep = false) : ICommand<RoleResponse>;
