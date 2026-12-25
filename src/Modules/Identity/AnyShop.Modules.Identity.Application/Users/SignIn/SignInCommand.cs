using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Modules.Identity.Domain.Users;

namespace AnyShop.Modules.Identity.Application.Users.SignIn;

/// <param name="Code">From the authenticator app, or a recovery code. The first answer says if it is needed.</param>
[Public]
public sealed record SignInCommand(string? Email, string? Password, string? Code = null) : ICommand<Guid>
{
    /// <summary>Never reveals the password, even if someone logs the command.</summary>
    public override string ToString() => nameof(SignInCommand);
}
