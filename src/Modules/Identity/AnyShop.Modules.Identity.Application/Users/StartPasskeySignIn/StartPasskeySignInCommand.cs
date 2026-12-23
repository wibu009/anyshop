using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Modules.Identity.Application.Abstractions;

namespace AnyShop.Modules.Identity.Application.Users.StartPasskeySignIn;

[Public]
public sealed record StartPasskeySignInCommand : ICommand<PasskeyChallenge>;
