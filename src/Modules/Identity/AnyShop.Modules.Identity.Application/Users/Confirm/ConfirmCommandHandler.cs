using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Application.Abstractions;
using AnyShop.Modules.Identity.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Identity.Application.Users.Confirm;

internal sealed class ConfirmCommandHandler(
    IPasskeys passkeys, PasswordCheck check, IUserRepository users, ICurrentAccess currentAccess, IUserSession session, IUnitOfWork unitOfWork,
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
        else if (await check.CheckAsync(user.Email, command.Password, ct) is { IsSuccess: false } wrong)
        {
            return wrong.Error;
        }

        await session.StartAsync(user, new Confirmation(clock.GetUtcNow(), command.ChallengeId is not null));
        return user.Id;
    }
}
