using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Identity.Application.Users.SignIn;

public sealed record SignInCommand(string? Email, string? Password) : ICommand<UserResponse>
{
    /// <summary>Never reveals the password, even if someone logs the command.</summary>
    public override string ToString() => nameof(SignInCommand);
}
