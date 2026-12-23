using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Application.Users;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Identity.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Identity.Application.Staff.DisableStaff;

internal sealed class DisableStaffCommandHandler(StaffDesk desk, IAuditLog audit) : ICommandHandler<DisableStaffCommand, StaffResponse>
{
    public async Task<Result<StaffResponse>> HandleAsync(DisableStaffCommand command, CancellationToken ct)
    {
        if (await desk.LockAsync(command.Id, ct) is not { } user)
        {
            return UserErrors.NotFound;
        }

        if (!user.IsDisabled)
        {
            user.Disable();
            audit.Record(AccountEvents.For(user, "disabled", $"Closed the account {user.Email}"));
        }

        return await desk.ShowAsync(user, ct);
    }
}
