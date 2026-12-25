using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Modules.Identity.Application.Security;

namespace AnyShop.Modules.Identity.Application.Authenticators.RemoveAuthenticator;

[SignedIn]
[Confirmed]
public sealed record RemoveAuthenticatorCommand : ICommand<ChangeOutcome>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => "account-security";
}
