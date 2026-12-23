using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Domain.Roles;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Identity.Application.Roles.GetRoles;

internal sealed class GetRolesQueryHandler(IReadDb db) : IQueryHandler<GetRolesQuery, RolesResponse>
{
    public async Task<Result<RolesResponse>> HandleAsync(GetRolesQuery query, CancellationToken ct) =>
        new RolesResponse([.. (await db.Query<Role>().OrderBy(r => r.Name).ToListAsync(ct)).Select(RoleResponse.From)], Enum.GetNames<Permission>());
}
