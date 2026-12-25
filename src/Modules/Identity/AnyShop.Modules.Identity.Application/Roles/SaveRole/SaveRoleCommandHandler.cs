using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Identity.Domain.Roles;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Identity.Application.Roles.SaveRole;

internal sealed class SaveRoleCommandHandler(IRoleRepository roles, IAuditLog audit, IUnitOfWork unitOfWork, Currency currency)
    : ICommandHandler<SaveRoleCommand, RoleResponse>
{
    public async Task<Result<RoleResponse>> HandleAsync(SaveRoleCommand command, CancellationToken ct)
    {
        if (command.Permissions?.FirstOrDefault(name => !Enum.GetNames<Permission>().Contains(name)) is { } unknown)
        {
            return RoleErrors.UnknownPermission(unknown);
        }

        RoleResponse? before = null;
        Role role;
        if (command.Id is { } id)
        {
            if (await roles.FindAsync(id, ct) is not { } existing)
            {
                return RoleErrors.NotFound;
            }

            (before, role) = (RoleResponse.From(existing), existing);
            var changed = role.Change(command.Name, command.Permissions, command.MaxDiscountPercent, command.MaxRefund, command.NeedsSecondStep, currency);
            if (!changed.IsSuccess)
            {
                return changed.Error;
            }
        }
        else
        {
            var created = Role.Create(command.Name, command.Permissions, command.MaxDiscountPercent, command.MaxRefund, command.NeedsSecondStep, currency);
            if (!created.IsSuccess)
            {
                return created.Error;
            }

            role = created.Value;
            roles.Add(role);
        }

        var after = RoleResponse.From(role);
        audit.Record(new AuditEvent(before is null ? "role.created" : "role.changed", "Role", role.Id.ToString(),
            $"{(before is null ? "Created" : "Changed")} the role \"{role.Name}\"") { Before = before, After = after });
        try
        {
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (UniqueConstraintException e) when (e.Constraint == UniqueConstraints.RoleName)
        {
            return RoleErrors.NameTaken(role.Name);
        }

        return after;
    }
}
