using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Application.Abstractions;
using AnyShop.Modules.Identity.Application.Sessions;
using AnyShop.Modules.Identity.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Identity.Application.Users.Confirm;

internal sealed class ConfirmCommandHandler(
    IPasskeys passkeys, PasswordCheck check, IUserRepository users, OwnAccount account, ICurrentAccess currentAccess, SessionDesk sessions, IUnitOfWork unitOfWork,
    TimeProvider clock) : ICommandHandler<ConfirmCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(ConfirmCommand command, CancellationToken ct)
    {
        var access = currentAccess.Get();
        var user = (await users.FindAsync(access.Actor.Id, ct))!;
        if (command.ChallengeId is { } challengeId)
        {
            var proved = await passkeys.FinishProvingAsync(user.Id, challengeId, command.Credential, ct);
            if (!proved.IsSuccess)
            {
                return proved.Error;
            }

            await unitOfWork.SaveChangesAsync(ct);
        }
        else if (access.HasPasskey)
        {
            return UserErrors.ConfirmWithPasskey;
        }
        else if (await check.ConfirmAsync(user, command.Password, command.Code, ct) is { IsSuccess: false } wrong)
        {
            return wrong.Error;
        }

        return await unitOfWork.InTransactionAsync<Guid>("account-security", async () =>
        {
            var locked = await account.LockAsync(ct);
            if (!locked.IsSuccess)
            {
                return locked.Error;
            }

            await sessions.ContinueAsync(locked.Value, new Confirmation(clock.GetUtcNow(), command.ChallengeId is not null), ct);
            return user.Id;
        }, ct);
    }
}
