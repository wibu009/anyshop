using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Modules.Identity.Application.Abstractions;

namespace AnyShop.Modules.Identity.Application.Passkeys.StartAddingPasskey;

[SignedIn]
[Confirmed]
public sealed record StartAddingPasskeyCommand : ICommand<PasskeyChallenge>;
