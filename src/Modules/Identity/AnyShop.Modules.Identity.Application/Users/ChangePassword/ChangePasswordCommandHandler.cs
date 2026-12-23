using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Application.Abstractions;
using AnyShop.Modules.Identity.Application.Security;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Identity.Domain.Security;
using AnyShop.Modules.Identity.Domain.Users;

namespace AnyShop.Modules.Identity.Application.Users.ChangePassword;

internal sealed class ChangePasswordCommandHandler(
    OwnAccount account, IPasswordHasher passwords, SensitiveChanges changes, IUserSession session, IAuditLog audit, ICurrentAccess currentAccess)
    : ICommandHandler<ChangePasswordCommand, ChangeOutcome>
{
    public async Task<Result<ChangeOutcome>> HandleAsync(ChangePasswordCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        Password.Check(checks, command.Password, "password");
        if (checks.Error is { } error)
        {
            return error;
        }

        var locked = await account.LockAsync(ct);
        if (!locked.IsSuccess)
        {
            return locked.Error;
        }

        var user = locked.Value;
        if (user.IsSample)
        {
            return AccessErrors.NotAllowed;
        }

        if (passwords.Verify(user.PasswordHash, command.Password!))
        {
            return UserErrors.SamePassword;
        }

        var hash = passwords.Hash(command.Password!);
        if (user.IsOwner)
        {
            var requested = await changes.RequestAsync(ChangeKind.OwnerPassword, "Change the password of the owner", new NewPassword(user.Id, hash), ct);
            if (!requested.IsSuccess || !requested.Value.IsApplied)
            {
                return requested;
            }
        }
        else
        {
            user.ChangePassword(hash);
            audit.Record(AccountEvents.For(user, "password-changed", $"{user.Email} chose a new password"));
        }

        // Every other session ends. This one continues with the new number.
        await session.StartAsync(user, currentAccess.Get().Confirmation);
        return ChangeOutcome.Applied;
    }
}
