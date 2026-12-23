using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Application.Abstractions;

namespace AnyShop.Modules.Identity.Application.Users.StartPasskeySignIn;

internal sealed class StartPasskeySignInCommandHandler(IPasskeys passkeys) : ICommandHandler<StartPasskeySignInCommand, PasskeyChallenge>
{
    /// <summary>Does not ask for an email, so it cannot reveal which accounts exist.</summary>
    public async Task<Result<PasskeyChallenge>> HandleAsync(StartPasskeySignInCommand command, CancellationToken ct) =>
        await passkeys.StartProvingAsync(user: null);
}
