using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Application.Security;
using AnyShop.Modules.Identity.Application.Users;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Identity.Domain.Users;

namespace AnyShop.Modules.Identity.Application.Staff.EnableStaff;

internal sealed class EnableStaffCommandHandler(StaffDesk desk, SecurityMessages messages, IAuditLog audit) : ICommandHandler<EnableStaffCommand, StaffResponse>
{
    public async Task<Result<StaffResponse>> HandleAsync(EnableStaffCommand command, CancellationToken ct)
    {
        if (await desk.LockAsync(command.Id, ct) is not { } user)
        {
            return UserErrors.NotFound;
        }

        if (user.IsDisabled)
        {
            user.Enable();
            audit.Record(AccountEvents.For(user, "enabled", $"Opened the account {user.Email} again"));
            await messages.TellOwnerAsync("An account is open again",
                $"The account {user.Email} can sign in again. If you did not do this, close it on the page \"Staff\", and sign out everywhere else on "
                + "the page \"My account\".", ct);
        }

        return await desk.ShowAsync(user, ct);
    }
}
