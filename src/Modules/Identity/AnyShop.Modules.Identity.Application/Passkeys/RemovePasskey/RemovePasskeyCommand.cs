using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Modules.Identity.Application.Security;

namespace AnyShop.Modules.Identity.Application.Passkeys.RemovePasskey;

[SignedIn]
[Confirmed]
public sealed record RemovePasskeyCommand(Guid Id) : ICommand<ChangeOutcome>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => "account-security";
}
