using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Modules.Identity.Domain.Users;

namespace AnyShop.Modules.Identity.Application.Users.SignIn;

[Public]
public sealed record SignInCommand(string? Email, string? Password) : ICommand<Guid>
{
    /// <summary>Never reveals the password, even if someone logs the command.</summary>
    public override string ToString() => nameof(SignInCommand);
}
