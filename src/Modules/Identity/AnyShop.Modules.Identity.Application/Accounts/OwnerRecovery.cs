using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain;
using AnyShop.Modules.Identity.Application.Abstractions;
using AnyShop.Modules.Identity.Application.Security;
using AnyShop.Modules.Identity.Application.Users;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Identity.Domain.Authenticators;
using AnyShop.Modules.Identity.Domain.Passkeys;
using AnyShop.Modules.Identity.Domain.Security;
using AnyShop.Modules.Identity.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Identity.Application.Accounts;

internal sealed class OwnerRecovery(
    IUserRepository users, IPasskeyRepository passkeys, IAuthenticatorRepository authenticators, ISecurityRepository security, IPasswordHasher passwords, IAuditLog audit,
    SecurityMessages messages, IUnitOfWork unitOfWork, IdentitySettings settings, TimeProvider clock) : IOwnerRecovery
{
    public async Task RecoverAsync(CancellationToken ct)
    {
        var password = settings.OwnerPassword;
        if (Password.FindProblem(password, (await users.FindOwnerAsync(ct))?.Email, name: null) is { } problem)
        {
            throw new InvalidOperationException($"Set Owner:Password to the new password. {problem}");
        }

        await unitOfWork.InTransactionAsync<bool>("account-security", async () =>
        {
            var owner = await users.LockAsync((await users.FindOwnerAsync(ct))?.Id
                ?? throw new InvalidOperationException("This shop has no owner account yet. Start the application once to create it."), ct);
            owner!.ChangePassword(passwords.Hash(password!));
            foreach (var passkey in await passkeys.GetByUserAsync(owner.Id, ct))
            {
                passkeys.Remove(passkey);
            }

            if (await authenticators.FindAsync(owner.Id, ct) is { } authenticator)
            {
                authenticators.Remove(authenticator);
            }

            foreach (var change in await security.GetWaitingAsync(ct))
            {
                change.Cancel(clock.GetUtcNow());
            }

            audit.Record(AccountEvents.For(owner, "recovered", $"Gave {owner.Email} a new password on the server") with { Actor = Actor.System });
            await messages.TellOwnerAsync("The owner's account was recovered",
                "Someone with access to the server gave your account a new password, removed its passkeys and authenticator app, and signed it out everywhere.", ct);
            return true;
        }, ct);
    }
}
