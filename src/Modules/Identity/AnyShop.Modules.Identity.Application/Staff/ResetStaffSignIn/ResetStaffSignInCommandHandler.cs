using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Application.Abstractions;
using AnyShop.Modules.Identity.Application.Users;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Identity.Domain.Authenticators;
using AnyShop.Modules.Identity.Domain.Passkeys;
using AnyShop.Modules.Identity.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Identity.Application.Staff.ResetStaffSignIn;

internal sealed class ResetStaffSignInCommandHandler(
    StaffDesk desk, IPasskeyRepository passkeys, IAuthenticatorRepository authenticators, IPasswordHasher passwords, IAuditLog audit)
    : ICommandHandler<ResetStaffSignInCommand, StaffResponse>
{
    public async Task<Result<StaffResponse>> HandleAsync(ResetStaffSignInCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        if (await desk.LockAsync(command.Id, ct) is not { } user)
        {
            return UserErrors.NotFound;
        }

        Password.Check(checks, command.Password, "password", user.Email, user.Name);
        if (checks.Error is { } error)
        {
            return error;
        }

        user.ResetPassword(passwords.Hash(command.Password!));
        foreach (var passkey in await passkeys.GetByUserAsync(user.Id, ct))
        {
            passkeys.Remove(passkey);
        }

        if (await authenticators.FindAsync(user.Id, ct) is { } authenticator)
        {
            authenticators.Remove(authenticator);
        }

        audit.Record(AccountEvents.For(user, "reset", $"Reset the sign-in of {user.Email}"));
        // Not read from the database, because the second steps are only removed when the transaction ends.
        return StaffResponse.From(user, hasPasskey: false, hasAuthenticator: false);
    }
}
