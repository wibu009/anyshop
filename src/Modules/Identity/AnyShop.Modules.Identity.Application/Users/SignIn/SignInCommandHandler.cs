using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Application.Abstractions;
using AnyShop.Modules.Identity.Application.Accounts;
using AnyShop.Modules.Identity.Domain.Users;

namespace AnyShop.Modules.Identity.Application.Users.SignIn;

internal sealed class SignInCommandHandler(
    IUserRepository users, IPasswordHasher passwords, IdentitySettings settings, IUserSession session)
    : ICommandHandler<SignInCommand, UserResponse>
{
    public async Task<Result<UserResponse>> HandleAsync(SignInCommand command, CancellationToken ct)
    {
        var user = await users.FindByEmailAsync(User.NormalizeEmail(command.Email), ct);
        var passwordOk = passwords.Verify(user?.PasswordHash, command.Password ?? "");
        if (user is null || !passwordOk || !settings.Allows(user.IsSample))
        {
            return UserErrors.SignInFailed;
        }

        await session.StartAsync(user);
        return UserResponse.From(user);
    }
}
