using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Application.Abstractions;
using AnyShop.Modules.Identity.Application.Accounts;
using AnyShop.Modules.Identity.Application.Authenticators;
using AnyShop.Modules.Identity.Application.Security;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Identity.Domain.Authenticators;
using AnyShop.Modules.Identity.Domain.Users;

namespace AnyShop.Modules.Identity.Application.Users;

/// <summary>The only place that compares a password. It counts wrong ones and wrong codes, so nobody can try a long list.</summary>
internal sealed class PasswordCheck(
    IUserRepository users, IPasswordHasher passwords, SecondStep secondStep, IdentitySettings settings, SecurityMessages messages, IAuditLog audit,
    IUnitOfWork unitOfWork, TimeProvider clock)
{
    /// <returns>The account, and what its second step said. The caller decides about an account without one.</returns>
    public async Task<Result<(User User, CodeAnswer Code)>> CheckAsync(string? email, string? password, string? code, CancellationToken ct)
    {
        var address = User.NormalizeEmail(email);

        // Slow on purpose, so it runs before the account is locked. The same work for an account that does not exist.
        var known = await users.FindByEmailAsync(address, ct);
        var hash = known?.PasswordHash;
        var isRight = passwords.Verify(hash, password ?? "");
        if (known is null || known.IsDisabled || !settings.Allows(known.IsSample))
        {
            return UserErrors.SignInFailed;
        }

        // Tries for one account take turns here, so none of them is missed.
        (User, CodeAnswer)? passed = null;
        var error = UserErrors.SignInFailed;
        await unitOfWork.InTransactionAsync<bool>($"sign-in:{known.Id}", async () =>
        {
            var user = (await users.LockAsync(known.Id, ct))!;
            var now = clock.GetUtcNow();
            if (user.IsLocked(now))
            {
                return true;
            }

            // The password may have been replaced while the slow comparison ran.
            if (isRight && user.PasswordHash == hash && !user.IsDisabled)
            {
                var answer = await secondStep.CheckAsync(user.Id, code, ct);
                if (answer == CodeAnswer.Missing)
                {
                    // Not a wrong try, and not a right one either: wrong codes before it still count.
                    error = AuthenticatorErrors.CodeNeeded;
                }
                else if (answer == CodeAnswer.Unreadable)
                {
                    error = AuthenticatorErrors.Unreadable;
                }
                else if (answer != CodeAnswer.Wrong)
                {
                    user.PassSignIn();
                    await TellAboutRecoveryAsync(user, answer, ct);
                    passed = (user, answer);
                }
                else
                {
                    error = AuthenticatorErrors.CodeWrong;
                    if (user.FailCode(now) is { } lockTime)
                    {
                        audit.Record(AccountEvents.By(user, "locked", $"Too many wrong codes for {user.Email}") with { Actor = Actor.System });
                        await messages.TellOwnerAsync("Someone knows a password",
                            $"Someone entered the right password of {user.Email}, but too many wrong codes. "
                            + $"The password does not work for the next {lockTime.TotalMinutes} minutes, and longer after every such try. If this was not you or your staff, "
                            + "choose a new password for the account.", ct);
                    }
                }
            }
            else if (user.FailSignIn(now))
            {
                audit.Record(AccountEvents.By(user, "locked", $"Too many wrong passwords for {user.Email}") with { Actor = Actor.System });
                await messages.TellOwnerAsync("Too many wrong passwords",
                    $"Someone entered {User.MaxFailedSignIns} wrong passwords for the account {user.Email}. "
                    + $"Its password does not work for the next {User.LockTime.TotalMinutes} minutes. If this was not you or your staff, "
                    + "make sure that the account has a passkey.", ct);
            }

            return true;
        }, ct);
        return passed is { } account ? account : error;
    }

    /// <summary>
    /// Asks a signed-in person again. It has its own count, so a stranger who tries passwords cannot keep the owner from
    /// adding a passkey. Too many wrong ones end the sessions, because someone else may be sitting there.
    /// </summary>
    public async Task<Result<User>> ConfirmAsync(User account, string? password, string? code, CancellationToken ct)
    {
        var hash = account.PasswordHash;
        var isRight = passwords.Verify(hash, password ?? "");
        User? passed = null;
        var error = UserErrors.WrongPassword;
        await unitOfWork.InTransactionAsync<bool>($"sign-in:{account.Id}", async () =>
        {
            var user = (await users.LockAsync(account.Id, ct))!;
            var isKnown = isRight && user.PasswordHash == hash;
            var answer = isKnown ? await secondStep.CheckAsync(user.Id, code, ct) : CodeAnswer.NotSetUp;
            if (answer == CodeAnswer.Missing)
            {
                error = AuthenticatorErrors.CodeNeeded;
            }
            else if (answer == CodeAnswer.Unreadable)
            {
                error = AuthenticatorErrors.Unreadable;
            }
            else if (isKnown && answer != CodeAnswer.Wrong)
            {
                user.PassConfirmation();
                await TellAboutRecoveryAsync(user, answer, ct);
                passed = user;
            }
            else if (user.FailConfirmation())
            {
                audit.Record(AccountEvents.By(user, "locked", $"Too many wrong passwords in an open session of {user.Email}") with { Actor = Actor.System });
                await messages.TellOwnerAsync("Wrong passwords in an open session",
                    $"Someone entered {User.MaxFailedSignIns} wrong passwords or codes in an open session of {user.Email}. The account was signed out everywhere.", ct);
            }

            if (answer == CodeAnswer.Wrong)
            {
                error = AuthenticatorErrors.CodeWrong;
            }

            return true;
        }, ct);
        return passed is null ? error : passed;
    }

    private Task TellAboutRecoveryAsync(User user, CodeAnswer answer, CancellationToken ct) =>
        answer != CodeAnswer.Recovery ? Task.CompletedTask : messages.TellAsync(user, "A recovery code was used",
            $"Someone used a recovery code of {user.Email}, which works only once. If this was not you, choose a new password "
            + "and set up the authenticator app again. That also makes new recovery codes.", ct);
}
