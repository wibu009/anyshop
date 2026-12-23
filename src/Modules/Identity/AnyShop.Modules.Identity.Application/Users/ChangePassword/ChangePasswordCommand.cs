using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Modules.Identity.Application.Security;
using AnyShop.Modules.Identity.Domain.Users;

namespace AnyShop.Modules.Identity.Application.Users.ChangePassword;

[SignedIn]
[Confirmed]
public sealed record ChangePasswordCommand(string? Password) : ICommand<ChangeOutcome>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => "account-security";

    /// <summary>Never reveals the password, even if someone logs the command.</summary>
    public override string ToString() => nameof(ChangePasswordCommand);
}
