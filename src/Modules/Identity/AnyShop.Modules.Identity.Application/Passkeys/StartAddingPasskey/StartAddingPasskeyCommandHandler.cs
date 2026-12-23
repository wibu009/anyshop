using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Identity.Application.Abstractions;
using AnyShop.Modules.Identity.Domain.Users;

namespace AnyShop.Modules.Identity.Application.Passkeys.StartAddingPasskey;

internal sealed class StartAddingPasskeyCommandHandler(IPasskeys passkeys, IUserRepository users, ICurrentAccess access)
    : ICommandHandler<StartAddingPasskeyCommand, PasskeyChallenge>
{
    public async Task<Result<PasskeyChallenge>> HandleAsync(StartAddingPasskeyCommand command, CancellationToken ct) =>
        await passkeys.StartAddingAsync((await users.FindAsync(access.Get().Actor.Id, ct))!);
}
