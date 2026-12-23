using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Application.Users;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Identity.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Identity.Application.Staff.DisableStaff;

/// <summary>Needs no confirmation, because closing an account has to be quick.</summary>
internal sealed class DisableStaffCommandHandler(StaffDesk desk, IAuditLog audit, IUnitOfWork unitOfWork)
    : ICommandHandler<DisableStaffCommand, StaffResponse>
{
    public async Task<Result<StaffResponse>> HandleAsync(DisableStaffCommand command, CancellationToken ct)
    {
        if (await desk.FindAsync(command.Id, ct) is not { } user)
        {
            return UserErrors.NotFound;
        }

        if (user.IsDisabled != command.IsDisabled)
        {
            if (command.IsDisabled)
            {
                user.Disable();
            }
            else
            {
                user.Enable();
            }

            audit.Record(command.IsDisabled
                ? AccountEvents.For(user, "disabled", $"Closed the account {user.Email}")
                : AccountEvents.For(user, "enabled", $"Opened the account {user.Email} again"));
            await unitOfWork.SaveChangesAsync(ct);
        }

        return await desk.ShowAsync(user, ct);
    }
}
