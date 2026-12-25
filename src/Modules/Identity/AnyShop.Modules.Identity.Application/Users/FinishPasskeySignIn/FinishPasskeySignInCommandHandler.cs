using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Application.Abstractions;
using AnyShop.Modules.Identity.Application.Sessions;
using AnyShop.Modules.Identity.Application.Accounts;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Identity.Domain.Passkeys;
using AnyShop.Modules.Identity.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Identity.Application.Users.FinishPasskeySignIn;

internal sealed class FinishPasskeySignInCommandHandler(
    IPasskeys passkeys, IUserRepository users, IdentitySettings settings, SessionDesk sessions, IAuditLog audit,
    TimeProvider clock) : ICommandHandler<FinishPasskeySignInCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(FinishPasskeySignInCommand command, CancellationToken ct)
    {
        var proved = await passkeys.FinishProvingAsync(userId: null, command.ChallengeId, command.Credential, ct);
        if (!proved.IsSuccess)
        {
            return proved.Error;
        }

        var user = (await users.FindAsync(proved.Value, ct))!;
        if (user.IsDisabled || !settings.Allows(user.IsSample))
        {
            return PasskeyErrors.Refused;
        }

        audit.Record(AccountEvents.By(user, "signed-in", $"{user.Email} signed in with a passkey"));
        await sessions.StartAsync(user, "with a passkey", new Confirmation(clock.GetUtcNow(), WithPasskey: true), ct);
        return user.Id;
    }
}
