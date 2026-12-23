using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Modules.Identity.Application.Abstractions;

namespace AnyShop.Modules.Identity.Application.Users.StartConfirmation;

/// <summary>Asks the person behind an open session to use their passkey again.</summary>
[SignedIn]
public sealed record StartConfirmationCommand : ICommand<PasskeyChallenge>;
