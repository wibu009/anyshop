using AnyShop.Common.Application.Data;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Application.Abstractions;
using AnyShop.Modules.Identity.Application.Accounts;
using AnyShop.Modules.Identity.Application.Security;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Identity.Domain.Users;

namespace AnyShop.Modules.Identity.Application.Users;

/// <summary>The only place that compares a password. It counts wrong ones, so nobody can try a long list.</summary>
internal sealed class PasswordCheck(
    IUserRepository users, IPasswordHasher passwords, IdentitySettings settings, SecurityMessages messages, IAuditLog audit,
    IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<User>> CheckAsync(string? email, string? password, CancellationToken ct)
    {
        var address = User.NormalizeEmail(email);

        // Slow on purpose, so it runs before the account is locked. The same work for an account that does not exist.
        var known = await users.FindByEmailAsync(address, ct);
        var isRight = passwords.Verify(known?.PasswordHash, password ?? "");
        if (known is null || known.IsDisabled || !settings.Allows(known.IsSample))
        {
            return UserErrors.SignInFailed;
        }

        // Tries for one account take turns here, so none of them is missed.
        User? passed = null;
        await unitOfWork.InTransactionAsync<bool>($"sign-in:{known.Id}", async () =>
        {
            var user = (await users.LockAsync(known.Id, ct))!;
            var now = clock.GetUtcNow();
            if (user.IsLocked(now))
            {
                return true;
            }

            if (isRight && !user.IsDisabled)
            {
                user.PassSignIn();
                passed = user;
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
        return passed is null ? UserErrors.SignInFailed : passed;
    }
}
