using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Identity.Application.Roles.GetRoles;

[OwnerOnly]
public sealed record GetRolesQuery : IQuery<RolesResponse>;

/// <param name="Permissions">Everything a role can allow.</param>
public sealed record RolesResponse(IReadOnlyList<RoleResponse> Roles, IReadOnlyList<string> Permissions);
