using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Modules.Identity.Application.Security;

namespace AnyShop.Modules.Identity.Application.Passkeys.AddPasskey;

/// <param name="Name">For the person, for example "My phone".</param>
[SignedIn]
[Confirmed]
public sealed record AddPasskeyCommand(Guid ChallengeId, string? Credential, string? Name) : ICommand<ChangeOutcome>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => "account-security";
}
