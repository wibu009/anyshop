using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Application.Users;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Identity.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Identity.Application.Staff.ChangeStaff;

/// <summary>The next request of the person already follows the new role, because access is loaded every time.</summary>
internal sealed class ChangeStaffCommandHandler(StaffDesk desk, StaffInput input, IAuditLog audit, IUnitOfWork unitOfWork)
    : ICommandHandler<ChangeStaffCommand, StaffResponse>
{
    public async Task<Result<StaffResponse>> HandleAsync(ChangeStaffCommand command, CancellationToken ct)
    {
        if (await desk.FindAsync(command.Id, ct) is not { } user)
        {
            return UserErrors.NotFound;
        }

        var work = await input.ReadAsync(command.RoleId, command.AllLocations, command.LocationIds, ct);
        if (!work.IsSuccess)
        {
            return work.Error;
        }

        var before = await desk.ShowAsync(user, ct);
        var changed = user.ChangeStaff(command.Name, work.Value);
        if (!changed.IsSuccess)
        {
            return changed.Error;
        }

        var after = await desk.ShowAsync(user, ct);
        audit.Record(AccountEvents.For(user, "changed", $"Changed the account {user.Email}") with { Before = before, After = after });
        await unitOfWork.SaveChangesAsync(ct);
        return after;
    }
}
