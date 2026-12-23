using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;

namespace AnyShop.Modules.Identity.Application.Users.FinishPasskeySignIn;

[Public]
public sealed record FinishPasskeySignInCommand(Guid ChallengeId, string? Credential) : ICommand<Guid>;
